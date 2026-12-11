using MySqlConnector;

namespace AmaSon.Infraestructura.Datos;

/// <summary>Convierte los errores de MySQL en un código HTTP y un mensaje en español para el usuario.</summary>
public static class TraductorErroresBd
{
    public static (int Estado, string Mensaje)? Traducir(Exception ex)
    {
        for (var actual = ex; actual is not null; actual = actual.InnerException)
        {
            if (actual is MySqlException my)
                return Traducir(my.SqlState, my.Number, my.Message);
        }
        return null;
    }

    public static (int Estado, string Mensaje)? Traducir(string? sqlState, int numero, string mensaje) => (sqlState, numero) switch
    {
        // SIGNAL de los triggers: el mensaje ya está escrito para el usuario
        ("45000", _) => (409, mensaje),
        (_, 1062) => (409, "Ya existe un registro con ese dato."),
        (_, 3819) => (400, "Los datos no cumplen las reglas de la base de datos."),
        (_, 1451) => (409, "No se puede borrar: hay otros datos que dependen de este."),
        (_, 1452) => (400, "Se hace referencia a un dato que no existe."),
        (_, 1048) => (400, "Falta un dato obligatorio."),
        (_, 1406) => (400, "Uno de los datos es demasiado largo."),
        _ => null
    };
}
