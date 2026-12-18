namespace AmaSonReparto.Servicios;

// La cámara lee el mismo QR varias veces por segundo mientras lo tiene delante. Solo cuenta la primera:
// para volver a leerlo hay que apartarlo un momento (o enseñar otro).
public sealed class LecturaQr
{
    private static readonly TimeSpan Pausa = TimeSpan.FromSeconds(2);

    private string? _texto;
    private DateTimeOffset _vista;

    public bool EsNueva(string texto, DateTimeOffset ahora)
    {
        var nueva = texto != _texto || ahora - _vista > Pausa;
        Anotar(texto, ahora);
        return nueva;
    }

    public void Anotar(string texto, DateTimeOffset ahora)
    {
        _texto = texto;
        _vista = ahora;
    }
}
