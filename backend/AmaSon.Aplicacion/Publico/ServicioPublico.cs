using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Publico;

public sealed record PuntoRecogida(
    int Id, string Nombre, string Direccion, string Ciudad, string CodigoPostal, string? Horario, string? Telefono,
    decimal? Latitud, decimal? Longitud, double? DistanciaKm);

public sealed record ProductoDestacado(int Id, string Nombre, decimal Precio, string? ImagenUrl, bool Disponible, double? Valoracion, int Vendidos);

public sealed record DatosContacto(string? Email, string? Telefono, string? Direccion);

/// <summary>Lo que se ve sin iniciar sesión: puntos de recogida, más vendidos y datos de contacto.</summary>
public sealed class ServicioPublico(AmasonContext bd)
{
    /// <summary>Puntos aprobados y activos. "buscar" es una ciudad o un código postal; con lat/lng, se ordenan por cercanía.</summary>
    public async Task<List<PuntoRecogida>> PuntosAsync(string? buscar, double? lat, double? lng, CancellationToken ct = default)
    {
        var q = bd.PuntoColaborador.AsNoTracking().Where(p => p.Estado == "aprobada" && p.Activo != false);
        var texto = Validaciones.Limpio(buscar);
        if (texto is not null)
            q = Validaciones.EsCodigoPostal(texto)
                ? q.Where(p => p.CodigoPostal == texto)
                : q.Where(p => p.Ciudad.Contains(texto) || p.CodigoPostal.StartsWith(texto));

        var puntos = await q.OrderBy(p => p.Ciudad).ThenBy(p => p.NombreComercial).ToListAsync(ct);
        var lista = puntos.Select(p => new PuntoRecogida(
            p.IdUsuario, p.NombreComercial, p.Direccion, p.Ciudad, p.CodigoPostal, p.Horario, p.Telefono, p.Latitud, p.Longitud,
            lat is { } la && lng is { } lo && p.Latitud is { } pla && p.Longitud is { } plo
                ? Math.Round(Geo.DistanciaKm(la, lo, (double)pla, (double)plo), 1)
                : null)).ToList();
        return lat is null ? lista : [.. lista.OrderBy(p => p.DistanciaKm ?? double.MaxValue)];
    }

    /// <summary>Productos propios más vendidos (sin contar pedidos cancelados).</summary>
    public async Task<List<ProductoDestacado>> MasVendidosAsync(int cantidad, CancellationToken ct = default) =>
        await bd.Producto.AsNoTracking()
            .Where(p => p.IdEmpresaNavigation.Tipo == "propia" && p.Activo != false && p.Precio != null)
            .Select(p => new
            {
                p.IdProducto, p.Nombre, Precio = p.Precio!.Value, p.ImagenUrl, Stock = p.Stock ?? 0,
                Valoracion = p.Resena.Average(r => (double?)r.Puntuacion),
                Vendidos = p.LineaPedido.Where(l => l.IdPedidoNavigation.Estado != "cancelado").Sum(l => (int?)l.Cantidad) ?? 0
            })
            .OrderByDescending(p => p.Vendidos).ThenBy(p => p.Nombre)
            .Take(Math.Clamp(cantidad, 1, 12))
            .Select(p => new ProductoDestacado(p.IdProducto, p.Nombre, p.Precio, p.ImagenUrl, p.Stock > 0,
                p.Valoracion == null ? null : Math.Round(p.Valoracion.Value, 1), p.Vendidos))
            .ToListAsync(ct);

    public async Task<DatosContacto> ContactoAsync(CancellationToken ct = default)
    {
        var valores = await bd.Configuracion.AsNoTracking()
            .Where(c => c.Clave == "email_contacto" || c.Clave == "telefono_contacto" || c.Clave == "direccion_empresa")
            .ToDictionaryAsync(c => c.Clave, c => c.Valor, ct);
        return new DatosContacto(valores.GetValueOrDefault("email_contacto"), valores.GetValueOrDefault("telefono_contacto"),
            valores.GetValueOrDefault("direccion_empresa"));
    }
}
