using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>Una empresa cuyos paquetes reparte logística (amaSón o una colaboradora) y cómo van.</summary>
/// <param name="Tipo">propia (la tienda de amaSón) o colaboradora.</param>
/// <param name="PorPreparar">En preparación: aún no han salido del almacén o hay que recogerlos.</param>
/// <param name="EnCamino">Enviados o en reparto.</param>
/// <param name="Entregados">Entregados en los últimos <see cref="ServicioEmpresasCliente.DiasEntregados"/> días.</param>
/// <param name="Incidencias">Incidencias de sus paquetes sin resolver.</param>
public sealed record EmpresaCliente(
    int Id, string Nombre, string Tipo, bool Activa, int PorPreparar, int EnCamino, int EnPunto, int Entregados, int Incidencias);

/// <param name="Ruta">La ruta en la que va, si ya tiene.</param>
public sealed record PaqueteEmpresaCliente(
    int Id, string Numero, string Estado, string Destinatario, string Destino, decimal PesoKg, DateTime? FechaEstimada, int? Ruta, bool Recoger);

/// <summary>
/// Logística como un servicio aparte de la tienda (PB-73): reparte para varias empresas cliente, amaSón una más,
/// y ve de un vistazo cuánto trabajo tiene de cada una. Lo que se reparte y cómo se planifica no cambia por ser de una u otra.
/// </summary>
public sealed class ServicioEmpresasCliente(AmasonContext bd)
{
    public const int DiasEntregados = 30;
    /// <summary>Paquetes en curso que se enseñan de una empresa, como mucho.</summary>
    public const int MaximoPaquetes = 200;

    private static readonly string[] Terminados = ["entregado", "cancelado", "devuelto"];

    /// <summary>Las activas y las que aún tienen algo en curso. Primero amaSón y luego las que más trabajo dan.</summary>
    public async Task<List<EmpresaCliente>> ListarAsync(CancellationToken ct = default)
    {
        var desde = DateTime.Today.AddDays(-DiasEntregados);
        var empresas = await bd.Empresa.AsNoTracking()
            .Select(e => new EmpresaCliente(e.IdEmpresa, e.Nombre, e.Tipo, e.Activa != false,
                e.Paquete.Count(p => p.Estado == "en_preparacion"),
                e.Paquete.Count(p => p.Estado == "enviado" || p.Estado == "en_reparto"),
                e.Paquete.Count(p => p.Estado == "en_punto_recogida"),
                e.Paquete.Count(p => p.Estado == "entregado" && p.FechaEntrega >= desde),
                e.Paquete.SelectMany(p => p.IncidenciaPaquete).Count(i => !i.Resuelta)))
            .ToListAsync(ct);
        return empresas.Where(e => e.Activa || e.PorPreparar + e.EnCamino + e.EnPunto > 0)
            .OrderBy(e => e.Tipo == "propia" ? 0 : 1).ThenByDescending(e => e.PorPreparar + e.EnCamino + e.EnPunto).ThenBy(e => e.Nombre)
            .ToList();
    }

    /// <summary>Lo que logística tiene en curso de una empresa: lo más antiguo primero.</summary>
    public async Task<List<PaqueteEmpresaCliente>> PaquetesAsync(int idEmpresa, CancellationToken ct = default)
    {
        if (!await bd.Empresa.AnyAsync(e => e.IdEmpresa == idEmpresa, ct)) throw new ExcepcionNegocio(404, "No se ha encontrado esa empresa.");
        return await bd.Paquete.AsNoTracking().Where(p => p.IdEmpresa == idEmpresa && !Terminados.Contains(p.Estado))
            .OrderBy(p => p.IdPaquete).Take(MaximoPaquetes)
            .Select(p => new PaqueteEmpresaCliente(p.IdPaquete, p.NumeroSeguimiento, p.Estado, p.NombreDestinatario,
                p.IdPuntoNavigation != null && p.TipoEntrega == "punto_recogida"
                    ? p.IdPuntoNavigation.NombreComercial + ", " + p.IdPuntoNavigation.Ciudad
                    : p.DireccionDestino + ", " + p.CpDestino,
                p.PesoKg, p.FechaEstimada, p.IdRuta, p.DireccionOrigen != null && p.Estado == "en_preparacion"))
            .ToListAsync(ct);
    }
}
