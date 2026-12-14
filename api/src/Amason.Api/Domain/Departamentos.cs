using System.Globalization;

namespace Amason.Api.Domain;

// Los mismos departamentos que crea la tabla departamento de la BD (esquema v11).
// Cuando la API use MySQL, saldrán de esa tabla.
public static class Departamentos
{
    public static readonly IReadOnlyList<string> Todos =
        ["Dirección", "Administración", "Logística", "Reparto", "Compras", "Contabilidad"];

    // Devuelve el nombre oficial sin importar mayúsculas ni tildes ("logistica" -> "Logística").
    // Null si no existe.
    public static string? Buscar(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return null;
        return Todos.FirstOrDefault(d => string.Compare(d, nombre.Trim(), CultureInfo.InvariantCulture,
            CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0);
    }
}
