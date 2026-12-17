using System.Collections.Concurrent;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Infraestructura.Correo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Tienda;

/// <summary>
/// El modelo 3D de cada producto de la tienda, generado aquí a partir de sus fotos y sus medidas, sin que nadie tenga que
/// hacerlo a mano. Las fotos de la galería van por orden: 1 delante, 2 detrás, 3 arriba y 4 abajo.
/// Se genera la primera vez que se pide y se guarda en memoria; si cambian las fotos o las medidas, sale otro.
/// </summary>
public sealed class ServicioModelos3d(ServicioCatalogo catalogo, AlmacenAdjuntos almacen)
{
    public static readonly string[] Vistas = [GeneradorModelo3d.Delante, GeneradorModelo3d.Detras, GeneradorModelo3d.Arriba, GeneradorModelo3d.Abajo];
    private const string PrefijoFotos = "/api/tienda/fotos/";

    // shortcut: en memoria y sin límite (unos 200 KB por producto); con miles de productos, guardarlos en el almacén
    private static readonly ConcurrentDictionary<string, Modelo3d> Generados = new();

    /// <summary>El modelo y la foto de cada vista, o un 404 si al producto le faltan las medidas o la foto de delante.</summary>
    public async Task<ModeloProducto> ModeloAsync(int id, CancellationToken ct = default)
    {
        var p = await catalogo.DeLaTienda().Where(x => x.IdProducto == id)
                    .Select(x => new { x.AnchoCm, x.AltoCm, x.LargoCm, Fotos = x.ImagenProducto.Where(i => i.Orden <= 4).Select(i => new { i.Orden, i.Url }).ToList() })
                    .FirstOrDefaultAsync(ct)
                ?? throw new ExcepcionNegocio(404, "Ese producto no está en la tienda.");
        var fotos = p.Fotos.Where(f => f.Url.StartsWith(PrefijoFotos)).ToDictionary(f => Vistas[f.Orden - 1], f => f.Url);
        if (p.AnchoCm is not > 0 || p.AltoCm is not > 0 || p.LargoCm is not > 0 || !fotos.ContainsKey(GeneradorModelo3d.Delante))
            throw new ExcepcionNegocio(404, "Este producto aún no tiene modelo 3D.");

        var clave = $"{id}|{p.AnchoCm}|{p.AltoCm}|{p.LargoCm}|{string.Join('|', fotos.OrderBy(f => f.Key).Select(f => f.Value))}";
        if (!Generados.TryGetValue(clave, out var modelo))
        {
            var bytes = new Dictionary<string, byte[]>();
            foreach (var (vista, url) in fotos)
                if (await almacen.LeerAsync($"{ServicioProductosVendedor.CarpetaFotos}/{url[PrefijoFotos.Length..]}", ct) is { } b) bytes[vista] = b;
            if (!bytes.ContainsKey(GeneradorModelo3d.Delante)) throw new ExcepcionNegocio(404, "Este producto aún no tiene modelo 3D.");
            try
            {
                modelo = await Task.Run(() => GeneradorModelo3d.Generar((double)p.AnchoCm!, (double)p.AltoCm!, (double)p.LargoCm!, bytes), ct);
            }
            catch (ArgumentException)
            {
                throw new ExcepcionNegocio(404, "Este producto aún no tiene modelo 3D.");
            }
            foreach (var viejo in Generados.Keys.Where(k => k.StartsWith($"{id}|"))) Generados.TryRemove(viejo, out _);
            Generados[clave] = modelo;
        }
        return new ModeloProducto(modelo, fotos.Where(f => modelo.Vistas.ContainsKey(f.Key)).ToDictionary());
    }
}

/// <param name="Fotos">La URL de la foto de cada vista que se ha usado.</param>
public sealed record ModeloProducto(Modelo3d Modelo, Dictionary<string, string> Fotos);
