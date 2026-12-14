namespace AmaSon.Shared;

// Roles que pueden entrar en la app. Los textos son los mismos que la columna
// "nombre" de la tabla "rol" de la base de datos.
public static class Roles
{
    public const string Administrador = "Administrador"; // Ve todas las rutas
    public const string Repartidor = "Repartidor";       // Ve solo la suya
    public const string PuntoRecogida = "PuntoRecogida"; // Ve los paquetes que llegan a su tienda y su QR
}
