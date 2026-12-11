namespace AmaSon.Aplicacion.Comun;

/// <summary>Error previsto que se devuelve al usuario tal cual, con su código HTTP.</summary>
public sealed class ExcepcionNegocio(int estado, string mensaje) : Exception(mensaje)
{
    public int Estado { get; } = estado;
}
