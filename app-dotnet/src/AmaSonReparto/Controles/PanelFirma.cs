using AmaSon.Shared;

namespace AmaSonReparto.Controles;

// Recuadro para firmar con el dedo (o con el ratón en Windows).
public sealed class PanelFirma : GraphicsView, IDrawable
{
    private readonly List<List<PointF>> _trazos = [];

    public bool TieneFirma { get; private set; }

    public event EventHandler? Cambiada;

    public PanelFirma()
    {
        Drawable = this;
        StartInteraction += (_, e) =>
        {
            if (e.Touches.Length > 0)
                _trazos.Add([Dentro(e.Touches[0])]);
        };
        DragInteraction += (_, e) =>
        {
            if (_trazos.Count == 0 || e.Touches.Length == 0) return;
            var punto = Dentro(e.Touches[0]);
            if (_trazos[^1][^1].Equals(punto)) return;
            _trazos[^1].Add(punto);
            if (!TieneFirma)
            {
                TieneFirma = true;
                Cambiada?.Invoke(this, EventArgs.Empty);
            }
            Invalidate();
        };
    }

    // null si no ha firmado
    public string? Leer() => Width <= 0 || Height <= 0 ? null : FirmaCompacta.Crear(
        _trazos.Select(trazo => trazo.Select(p => (p.X / Width, p.Y / Height)).ToArray()));

    public void Borrar()
    {
        TieneFirma = false;
        _trazos.Clear();
        Invalidate();
        Cambiada?.Invoke(this, EventArgs.Empty);
    }

    public void Draw(ICanvas canvas, RectF zona)
    {
        canvas.StrokeColor = Color.FromArgb("#0F3D2E"); // Color "Marca"
        canvas.StrokeSize = 3;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        foreach (var trazo in _trazos)
        {
            var linea = new PathF(trazo[0]);
            foreach (var punto in trazo.Skip(1))
                linea.LineTo(punto);
            canvas.DrawPath(linea);
        }
    }

    private PointF Dentro(PointF punto) =>
        new(Math.Clamp(punto.X, 0, (float)Width), Math.Clamp(punto.Y, 0, (float)Height));
}
