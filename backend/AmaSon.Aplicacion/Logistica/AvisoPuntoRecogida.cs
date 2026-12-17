using System.Globalization;
using System.Text;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>
/// Correo al cliente cuando el repartidor deja su paquete en el punto de recogida que eligió: dónde está, qué necesita
/// para recogerlo y qué lleva el pedido. La app de reparto manda el mismo correo desde su API (AvisoPunto.cs).
/// </summary>
public sealed class AvisoPuntoRecogida(AmasonContext bd, CorreoSistema correo, ILogger<AvisoPuntoRecogida> log)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>El paquete ya está en el punto: si el correo falla, se anota y la entrega sigue adelante.</summary>
    public async Task EnviarAsync(int idPaquete)
    {
        try
        {
            using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var p = await bd.Paquete.AsNoTracking().AsSplitQuery()
                .Include(x => x.IdPuntoNavigation).Include(x => x.IdClienteNavigation)
                .Include(x => x.IdPedidoNavigation!).ThenInclude(x => x.IdClienteNavigation)
                .Include(x => x.IdPedidoNavigation!).ThenInclude(x => x.LineaPedido).ThenInclude(l => l.IdProductoNavigation)
                .SingleAsync(x => x.IdPaquete == idPaquete, limite.Token);
            var cliente = p.IdPedidoNavigation?.IdClienteNavigation ?? p.IdClienteNavigation;
            if (p.IdPuntoNavigation is not { } punto || (cliente?.Email ?? p.EmailDestinatario) is not { } email) return;
            var paquetes = p.IdPedido is null ? 1 : await bd.Paquete.CountAsync(x => x.IdPedido == p.IdPedido, limite.Token);

            var asunto = p.IdPedido is { } id
                ? $"Tu pedido {id} ya está en el punto de recogida"
                : $"Tu paquete {p.NumeroSeguimiento} ya está en el punto de recogida";
            await correo.EnviarAsync(email, asunto, Cuerpo(p, punto, cliente?.Nombre ?? p.NombreDestinatario, paquetes), limite.Token);
        }
        catch (Exception e)
        {
            log.LogError(e, "No se ha podido avisar al cliente de que el paquete {Paquete} está en el punto de recogida", idPaquete);
        }
    }

    private static string Cuerpo(Paquete p, PuntoColaborador punto, string cliente, int paquetes)
    {
        var direccion = $"{punto.Direccion}, {punto.CodigoPostal} {punto.Ciudad}";
        var t = new StringBuilder();
        t.Append($"Hola, {cliente}:\n\nTu paquete ya te espera en el punto de recogida que elegiste.\n\n");
        t.Append($"DÓNDE RECOGERLO\n{punto.NombreComercial}\n{direccion}\n");
        if (!string.IsNullOrWhiteSpace(punto.Horario)) t.Append($"Horario: {punto.Horario}\n");
        if (!string.IsNullOrWhiteSpace(punto.Telefono)) t.Append($"Teléfono: {punto.Telefono}\n");
        t.Append($"Ver en el mapa: https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(direccion)}\n\n");
        t.Append($"QUÉ NECESITAS\nCódigo de recogida: {p.CodigoRecogida}\nEl DNI o NIE de quien lo recoja\n\nTU PEDIDO\n");
        if (p.IdPedidoNavigation is { } pedido) t.Append($"Pedido {pedido.IdPedido} del {pedido.Fecha:dd'/'MM'/'yyyy}\n");
        t.Append($"Número de seguimiento: {p.NumeroSeguimiento}\nA nombre de: {p.NombreDestinatario}\n");
        if (p.IdPedidoNavigation is { } x)
        {
            foreach (var l in x.LineaPedido.OrderBy(l => l.IdProductoNavigation.Nombre))
                t.Append($"- {l.Cantidad} x {l.IdProductoNavigation.Nombre}\n");
            t.Append(Es, $"Subtotal: {x.Subtotal:0.00} €\nEnvío: {x.CosteEnvio:0.00} €\nImpuestos: {x.Impuestos:0.00} €\nTotal: {x.Total:0.00} €\n");
        }
        if (paquetes > 1) t.Append($"Este pedido va en {paquetes} paquetes. Este correo es solo del paquete {p.NumeroSeguimiento}.\n");
        return t.Append("\namaSón").ToString();
    }
}
