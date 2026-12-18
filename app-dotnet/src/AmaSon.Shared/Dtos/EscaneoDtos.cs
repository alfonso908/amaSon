namespace AmaSon.Shared.Dtos;

// Escanear la etiqueta de un paquete: el QR que crea la web al hacer el pedido (paquete.codigo_qr) o, si está
// dañado, el número de seguimiento impreso al lado (paquete.numero_seguimiento, "AMS000000001").

// POST api/reparto/escanear
public sealed record EscanearRequest(string? Codigo);

public enum AccionEscaneo
{
    Cargado = 0,    // Sale del almacén: está en la furgoneta
    EnReparto = 1,  // Se ha cargado con la ruta ya en marcha
    Recogida = 2,   // Era una devolución: se la lleva el repartidor
    Entregar = 3    // Ya estaba en reparto: no cambia nada, hay que abrir su entrega en el mapa
}

public sealed record EscaneoDto(int IdPaquete, string Numero, AccionEscaneo Accion);

// GET api/admin/pedidos/paquete?codigo=...   De qué pedido es un paquete (null si es un envío sin pedido)
public sealed record PaqueteEscaneadoDto(string Numero, string Estado, int? IdPedido);

public static class CodigoPaquete
{
    public const int Maximo = 64;   // Lo que mide paquete.codigo_qr

    public static bool EsValido(string? leido) => leido?.Trim().Length is > 0 and <= Maximo;

    // ¿Lo leído es la etiqueta de este paquete? Vale el QR o el número, en mayúsculas o en minúsculas.
    public static bool Es(string? leido, string codigoQr, string? numero)
    {
        var texto = leido?.Trim();
        return !string.IsNullOrEmpty(texto)
            && (texto.Equals(codigoQr, StringComparison.OrdinalIgnoreCase)
                || texto.Equals(numero, StringComparison.OrdinalIgnoreCase));
    }
}
