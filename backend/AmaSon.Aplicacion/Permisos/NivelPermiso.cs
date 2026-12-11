namespace AmaSon.Aplicacion.Permisos;

/// <summary>Niveles de usuario_permiso: cada uno incluye al anterior.</summary>
public enum NivelPermiso
{
    Leer = 1,
    Editar = 2,
    Total = 3
}

public static class NivelesPermiso
{
    public static NivelPermiso Desde(string nivel) => nivel switch
    {
        "leer" => NivelPermiso.Leer,
        "editar" => NivelPermiso.Editar,
        "total" => NivelPermiso.Total,
        _ => throw new ArgumentOutOfRangeException(nameof(nivel), nivel, "Nivel de permiso desconocido")
    };

    public static string Texto(NivelPermiso nivel) => nivel.ToString().ToLowerInvariant();

    public static bool Suficiente(NivelPermiso asignado, NivelPermiso requerido) => asignado >= requerido;
}
