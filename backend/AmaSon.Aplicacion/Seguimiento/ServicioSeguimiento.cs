using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Seguimiento;

/// <summary>Qué puede ver quien consulta un paquete.</summary>
public enum AccesoSeguimiento
{
    /// <summary>Sin sesión o sin relación con el paquete: solo la ciudad.</summary>
    Publico,
    /// <summary>Trabajador con el permiso "paquetes": ubicación exacta, sin código.</summary>
    Empleado,
    /// <summary>Empresa colaboradora dueña del paquete: ubicación exacta, sin código.</summary>
    Empresa,
    /// <summary>Cliente del pedido o que hizo el envío: ubicación exacta y código de recogida.</summary>
    Cliente
}

public sealed record EventoVista(string Estado, DateTime Fecha, string? Ciudad, decimal? Latitud, decimal? Longitud);

public sealed record PuntoVista(int Id, string Nombre, string Direccion, string Ciudad, string CodigoPostal, string? Horario, decimal? Latitud, decimal? Longitud);

public sealed record SeguimientoVista(
    string NumeroSeguimiento,
    string Estado,
    string Acceso,
    string TipoEntrega,
    DateTime? FechaEstimada,
    TimeOnly? HoraEstimada,
    DateTime? FechaEntrega,
    string? EntregadoEn,
    string? CiudadActual,
    decimal? Latitud,
    decimal? Longitud,
    string? CodigoRecogida,
    string? NombreDestinatario,
    string? DireccionDestino,
    PuntoVista? Punto,
    List<EventoVista> Eventos);

public sealed record PaqueteResumen(string NumeroSeguimiento, string Estado, DateTime? FechaEstimada, DateTime? FechaEntrega, string NombreDestinatario, int? IdPedido);

public sealed class ServicioSeguimiento(AmasonContext bd, ServicioPermisos permisos)
{
    /// <param name="codigo">El número de seguimiento o lo que lleva el QR del paquete. Con los dos se ve lo mismo: el QR no da más acceso.</param>
    public async Task<SeguimientoVista> ConsultarAsync(string codigo, int? idUsuario, CancellationToken ct = default)
    {
        var texto = codigo?.Trim() ?? "";
        var numero = texto.ToUpperInvariant();
        var p = await bd.Paquete.AsNoTracking()
            .Include(x => x.IdPedidoNavigation)
            .Include(x => x.IdEmpresaNavigation)
            .Include(x => x.IdPuntoNavigation)
            .Include(x => x.IdRutaNavigation)
            .Include(x => x.EventoSeguimiento)
            .FirstOrDefaultAsync(x => x.NumeroSeguimiento == numero || x.CodigoQr == texto, ct)
            ?? throw new ExcepcionNegocio(404, "No encontramos ningún envío con ese número. Revisa que esté bien escrito.");

        var acceso = await AccesoAsync(p.IdPedidoNavigation?.IdCliente, p.IdCliente, p.IdEmpresaNavigation.IdCliente, idUsuario, ct);
        var exacto = acceso != AccesoSeguimiento.Publico;
        var eventos = p.EventoSeguimiento.OrderBy(e => e.Fecha).ThenBy(e => e.IdEvento).ToList();
        var ultimo = eventos.LastOrDefault();

        decimal? lat = null, lng = null;
        if (exacto)
        {
            (lat, lng) = (ultimo?.Latitud, ultimo?.Longitud);
            // En reparto, la última posición conocida de la furgoneta de su ruta
            if (p.Estado == "en_reparto" && p.IdRutaNavigation is { Estado: "en_curso" } ruta)
            {
                var pos = await bd.PosicionVehiculo.AsNoTracking()
                    .Where(v => v.IdRuta == ruta.IdRuta)
                    .OrderByDescending(v => v.FechaHora)
                    .FirstOrDefaultAsync(ct);
                if (pos is not null) (lat, lng) = (pos.Latitud, pos.Longitud);
            }
        }

        var punto = p.IdPuntoNavigation is { } pc
            ? new PuntoVista(pc.IdUsuario, pc.NombreComercial, pc.Direccion, pc.Ciudad, pc.CodigoPostal, pc.Horario, pc.Latitud, pc.Longitud)
            : null;

        return new SeguimientoVista(
            p.NumeroSeguimiento,
            p.Estado,
            acceso.ToString().ToLowerInvariant(),
            p.TipoEntrega,
            p.FechaEstimada,
            p.Estado == "en_reparto" ? p.HoraEstimada : null,
            p.FechaEntrega,
            p.EntregadoEn,
            ultimo?.Ciudad,
            lat, lng,
            acceso == AccesoSeguimiento.Cliente ? p.CodigoRecogida : null,
            exacto ? p.NombreDestinatario : null,
            exacto ? p.DireccionDestino : null,
            punto,
            eventos.Select(e => new EventoVista(e.Estado, e.Fecha, e.Ciudad,
                exacto ? e.Latitud : null, exacto ? e.Longitud : null)).ToList());
    }

    /// <summary>Los paquetes del cliente con sesión: los de sus pedidos, los que ha enviado él y, si es una empresa colaboradora, todos los suyos.</summary>
    public async Task<List<PaqueteResumen>> DelClienteAsync(int idUsuario, CancellationToken ct = default)
    {
        var idCliente = await IdClienteAsync(idUsuario, ct);
        if (idCliente is null) return [];
        return await bd.Paquete.AsNoTracking()
            .Where(p => p.IdCliente == idCliente || p.IdEmpresaNavigation.IdCliente == idCliente
                || (p.IdPedidoNavigation != null && p.IdPedidoNavigation.IdCliente == idCliente))
            .OrderByDescending(p => p.IdPaquete)
            .Select(p => new PaqueteResumen(p.NumeroSeguimiento, p.Estado, p.FechaEstimada, p.FechaEntrega, p.NombreDestinatario, p.IdPedido))
            .ToListAsync(ct);
    }

    /// <summary>Decide el acceso a partir de la base de datos, nunca de lo que diga el navegador.</summary>
    public async Task<AccesoSeguimiento> AccesoAsync(int? clientePedido, int? clienteRemitente, int? clienteEmpresa, int? idUsuario, CancellationToken ct = default)
    {
        if (idUsuario is not { } id) return AccesoSeguimiento.Publico;
        var idCliente = await IdClienteAsync(id, ct);
        // Primero la empresa: sus envíos también son pedidos suyos, pero el código es solo del destinatario
        if (idCliente is not null && idCliente == clienteEmpresa)
            return AccesoSeguimiento.Empresa;
        if (idCliente is not null && (idCliente == clientePedido || idCliente == clienteRemitente))
            return AccesoSeguimiento.Cliente;
        if (await permisos.TieneAsync(id, "paquetes", NivelPermiso.Leer, ct))
            return AccesoSeguimiento.Empleado;
        return AccesoSeguimiento.Publico;
    }

    private async Task<int?> IdClienteAsync(int idUsuario, CancellationToken ct) =>
        await bd.Cliente.Where(c => c.IdUsuario == idUsuario).Select(c => (int?)c.IdCliente).FirstOrDefaultAsync(ct);
}
