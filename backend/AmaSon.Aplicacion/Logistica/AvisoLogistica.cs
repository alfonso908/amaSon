using System.Text.Json;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>
/// Aviso en la campana de logística (departamento de "departamento_alertas_reparto") cuando un pedido ya se puede preparar:
/// uno por paquete, con la empresa cliente de la que es, su número y, si no sale del almacén de amaSón, dónde recogerlo.
/// Va con clave de texto para que cada uno lo lea en su idioma. No guarda: lo hace quien llama.
/// </summary>
public static class AvisoLogistica
{
    public const string ClavePreparar = "alerta.logistica.preparar";
    public const string ClaveRecoger = "alerta.logistica.recoger";

    public static async Task PedidoListoAsync(AmasonContext bd, int idPedido, CancellationToken ct = default)
    {
        var departamento = await bd.Departamento
            .Where(d => bd.Configuracion.Any(c => c.Clave == "departamento_alertas_reparto" && c.Valor == d.Nombre))
            .Select(d => (int?)d.IdDepartamento).FirstOrDefaultAsync(ct);
        if (departamento is null) return;
        var paquetes = await bd.Paquete.AsNoTracking().Where(x => x.IdPedido == idPedido)
            .Select(x => new { x.IdPaquete, x.NumeroSeguimiento, x.DireccionOrigen, x.CpOrigen, Empresa = x.IdEmpresaNavigation.Nombre })
            .ToListAsync(ct);
        foreach (var x in paquetes)
        {
            var origen = x.DireccionOrigen is null ? null : $"{x.DireccionOrigen} ({x.CpOrigen})";
            bd.Alerta.Add(new Alerta
            {
                IdDepartamento = departamento, Tipo = "cambio_estado_paquete", IdPaquete = x.IdPaquete, Fecha = DateTime.Now,
                ClaveTexto = origen is null ? ClavePreparar : ClaveRecoger,
                Parametros = JsonSerializer.Serialize(new { pedido = idPedido, empresa = x.Empresa, numero = x.NumeroSeguimiento, origen }),
                Mensaje = Corto(origen is null
                    ? $"Pedido {idPedido} ({x.Empresa}): el paquete {x.NumeroSeguimiento} está listo para preparar en el almacén."
                    : $"Pedido {idPedido} ({x.Empresa}): hay que recoger el paquete {x.NumeroSeguimiento} en {origen}."),
            });
        }
    }

    /// <summary>alerta.mensaje admite 255 caracteres.</summary>
    private static string Corto(string texto) => texto.Length <= 255 ? texto : texto[..254] + "…";
}
