namespace AmaSonReparto.Servicios;

// Se usa desde el hilo de la interfaz. Nunca se acumula un historial al perder cobertura.
internal sealed class EnvioPosiciones(Func<double, double, bool, CancellationToken, Task> enviar)
{
    internal static readonly TimeSpan Intervalo = TimeSpan.FromMilliseconds(500);
    private (double Lat, double Lon, bool Simulada, CancellationToken Token)? _pendiente;
    private bool _enviando;

    public void DescartarPendiente() => _pendiente = null;

    public async Task PublicarAsync(double lat, double lon, bool simulada, CancellationToken token)
    {
        if (token.IsCancellationRequested) return;
        _pendiente = (lat, lon, simulada, token);
        if (_enviando) return;
        _enviando = true;
        try
        {
            while (_pendiente is { } p)
            {
                _pendiente = null;
                if (!p.Token.IsCancellationRequested)
                    await enviar(p.Lat, p.Lon, p.Simulada, p.Token);
            }
        }
        finally { _enviando = false; }
    }
}
