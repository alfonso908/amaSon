using System.Globalization;
using System.Text;

namespace AmaSonApi.Models;

// Lo que se le cuenta al cliente cuando su paquete llega al punto de recogida,
// o cuando se lleva hacia él porque no había nadie en casa (enCamino).
// Pedido, fecha e importes van vacíos si el paquete no viene de un pedido.
public sealed record AvisoPunto(
    string Email, string Cliente, string NumeroSeguimiento, string CodigoRecogida, string Destinatario,
    string Punto, string Direccion, string CodigoPostal, string Ciudad, string? Horario, string? Telefono,
    int? Pedido, DateTime? Fecha, decimal? Subtotal, decimal? Envio, decimal? Impuestos, decimal? Total, int PaquetesPedido)
{
    public IReadOnlyList<(int Cantidad, string Producto)> Productos { get; init; } = [];

    // No estaba cuando se le fue a entregar: no eligió él este punto
    public bool ClienteAusente { get; init; }

    public string Asunto(bool enCamino) =>
        (Pedido is int pedido ? $"Tu pedido {pedido}" : $"Tu paquete {NumeroSeguimiento}")
        + (enCamino ? " va a un punto de recogida: no había nadie en casa" : " ya está en el punto de recogida");

    public string Mapa => "https://www.google.com/maps/search/?api=1&query="
        + Uri.EscapeDataString($"{Direccion}, {CodigoPostal} {Ciudad}");

    public string Cuerpo(bool enCamino)
    {
        var texto = new StringBuilder();
        void Linea(string linea = "") => texto.Append(linea).Append('\n');

        Linea($"Hola, {Cliente}:");
        Linea();
        if (enCamino)
        {
            Linea("Hemos ido a entregarte tu paquete y no había nadie para recibirlo.");
            Linea("Lo llevamos al punto de recogida más cercano. Espera a nuestro próximo correo: te avisaremos en cuanto puedas recogerlo.");
        }
        else
        {
            Linea(ClienteAusente
                ? "Tu paquete ya te espera en el punto de recogida. Lo hemos dejado ahí porque no había nadie en casa."
                : "Tu paquete ya te espera en el punto de recogida que elegiste.");
        }
        Linea();
        Linea("DÓNDE RECOGERLO");
        Linea(Punto);
        Linea($"{Direccion}, {CodigoPostal} {Ciudad}");
        if (!string.IsNullOrWhiteSpace(Horario)) Linea($"Horario: {Horario}");
        if (!string.IsNullOrWhiteSpace(Telefono)) Linea($"Teléfono: {Telefono}");
        Linea($"Ver en el mapa: {Mapa}");
        Linea();
        Linea("QUÉ NECESITAS");
        Linea($"Código de recogida: {CodigoRecogida}");
        Linea("El DNI o NIE de quien lo recoja");
        Linea();
        Linea("TU PEDIDO");
        if (Pedido is int pedido) Linea($"Pedido {pedido}" + (Fecha is { } fecha ? $" del {fecha:dd'/'MM'/'yyyy}" : ""));
        Linea($"Número de seguimiento: {NumeroSeguimiento}");
        Linea($"A nombre de: {Destinatario}");
        foreach (var (cantidad, producto) in Productos) Linea($"- {cantidad} x {producto}");
        if (Total is { } total)
        {
            Linea($"Subtotal: {Euros(Subtotal ?? 0)}");
            Linea($"Envío: {Euros(Envio ?? 0)}");
            Linea($"Impuestos: {Euros(Impuestos ?? 0)}");
            Linea($"Total: {Euros(total)}");
        }
        if (PaquetesPedido > 1)
            Linea($"Este pedido va en {PaquetesPedido} paquetes. Este correo es solo del paquete {NumeroSeguimiento}.");
        Linea();
        Linea("amaSón");
        return texto.ToString();
    }

    // Sin depender del idioma del servidor (el contenedor de Render no trae el español)
    private static string Euros(decimal importe) =>
        importe.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " €";
}
