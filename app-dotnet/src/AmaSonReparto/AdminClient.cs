using System.Net;
using System.Net.Http.Json;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto;

// Llamadas a la API que solo puede hacer el administrador (api/admin/...).
// Usa el mismo HttpClient y el mismo token que RutaRepartoClient.
internal static class AdminClient
{
    // La ruta actual de cada repartidor, sea del día que sea
    public static Task<List<RutaAdminDto>> ObtenerRutasAsync(CancellationToken cancellationToken) =>
        ObtenerListaAsync<RutaAdminDto>("api/admin/rutas", cancellationToken);

    // Todas las rutas de un día: planificadas, en curso y terminadas
    public static async Task<List<RutaAdminDto>> ObtenerRutasDelDiaAsync(DateOnly fecha, CancellationToken cancellationToken)
    {
        try
        {
            return await ObtenerListaAsync<RutaAdminDto>($"api/admin/rutas/dia?fecha={fecha:yyyy'-'MM'-'dd}", cancellationToken);
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound)
        {
            // Una API anterior no sabe buscar por día: se piden todas y se separan aquí
            var rutas = await ObtenerRutasAsync(cancellationToken);
            rutas.AddRange(await ObtenerListaAsync<RutaAdminDto>("api/admin/rutas/otras", cancellationToken));
            return rutas.Where(ruta => ruta.Ruta.Fecha == fecha).DistinctBy(ruta => ruta.Ruta.Id).ToList();
        }
    }

    public static Task<List<RepartidorDto>> ObtenerRepartidoresAsync(CancellationToken cancellationToken) =>
        ObtenerListaAsync<RepartidorDto>("api/admin/repartidores", cancellationToken);

    public static Task<List<PosicionFurgonetaDto>> ObtenerPosicionesAsync(CancellationToken cancellationToken) =>
        ObtenerListaAsync<PosicionFurgonetaDto>("api/admin/posiciones", cancellationToken);

    public static Task<List<PuntoAdminDto>> ObtenerPuntosAsync(CancellationToken cancellationToken) =>
        ObtenerListaAsync<PuntoAdminDto>("api/admin/puntos", cancellationToken);

    // Solo los activos que se pueden poner en el mapa
    public static Task<List<PuntoAdminDto>> ObtenerPuntosMapaAsync(CancellationToken cancellationToken) =>
        ObtenerListaAsync<PuntoAdminDto>("api/admin/puntos/mapa", cancellationToken);

    public static Task<string?> CrearPuntoAsync(NuevoPuntoRequest nuevo) =>
        EnviarAsync(HttpMethod.Post, "api/admin/puntos", nuevo, "No se pudo dar de alta el punto de recogida.");

    public static Task<List<PedidoResumenDto>> ObtenerPedidosAsync(CancellationToken cancellationToken) =>
        ObtenerListaAsync<PedidoResumenDto>("api/admin/pedidos", cancellationToken);

    // El pedido con sus productos, el cliente y los paquetes
    public static async Task<PedidoDetalleDto> ObtenerPedidoAsync(int idPedido, CancellationToken cancellationToken) =>
        (await ObtenerAsync<PedidoDetalleDto>($"api/admin/pedidos/{idPedido}", cancellationToken))!;

    // Los paquetes de una ruta, por orden de parada
    public static Task<List<PaqueteAdminDto>> ObtenerPaquetesDeRutaAsync(int idRuta, CancellationToken cancellationToken) =>
        ObtenerListaAsync<PaqueteAdminDto>($"api/admin/rutas/{idRuta}/paquetes", cancellationToken);

    // Un paquete con su QR, todos sus datos y su historial
    public static async Task<PaqueteAdminDto> ObtenerPaqueteAsync(int idPaquete, CancellationToken cancellationToken) =>
        (await ObtenerAsync<PaqueteAdminDto>($"api/admin/paquetes/{idPaquete}", cancellationToken))!;

    // El paquete de una etiqueta escaneada o de lo que dicta el repartidor: el QR, el número (AMS000000011, AMS11) o el id (11)
    public static async Task<PaqueteAdminDto> BuscarPaqueteAsync(string codigo, CancellationToken cancellationToken) =>
        (await ObtenerAsync<PaqueteAdminDto>($"api/admin/paquetes?codigo={Uri.EscapeDataString(codigo)}", cancellationToken))!;

    // Devuelve null si ha ido bien, o el mensaje de error para enseñarlo.
    public static Task<string?> CrearRepartidorAsync(NuevoRepartidorRequest nuevo) =>
        EnviarAsync(HttpMethod.Post, "api/admin/repartidores", nuevo, "No se pudo dar de alta al repartidor.");

    public static Task<string?> CambiarActivoAsync(int idRepartidor, bool activo) =>
        EnviarAsync(HttpMethod.Put, $"api/admin/repartidores/{idRepartidor}/activo",
            new CambiarActivoRequest(activo), "No se pudo cambiar el estado del repartidor.");

    public static string MensajeError(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Vuelve a iniciar sesión.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Esta pantalla es solo para el administrador.",
        HttpRequestException { StatusCode: HttpStatusCode.ServiceUnavailable or HttpStatusCode.NotFound } => error.Message,
        _ => "No se pudieron cargar los datos. Comprueba la conexión e inténtalo de nuevo."
    };

    private static async Task<List<T>> ObtenerListaAsync<T>(string ruta, CancellationToken cancellationToken) =>
        await ObtenerAsync<List<T>>(ruta, cancellationToken) ?? [];

    private static async Task<T?> ObtenerAsync<T>(string ruta, CancellationToken cancellationToken)
    {
        using var peticion = await RutaRepartoClient.CrearPeticionAsync(HttpMethod.Get, ruta);
        using var respuesta = await RutaRepartoClient.Api.SendAsync(peticion, cancellationToken);
        if (respuesta.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.NotFound)
        {
            // Por ejemplo, la API no puede conectar con MySQL o el pedido no existe: enseñamos su explicación.
            var problema = await LeerProblemaAsync(respuesta, cancellationToken);
            throw new HttpRequestException(problema ?? "El servidor no está disponible.", null, respuesta.StatusCode);
        }
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    private static async Task<string?> EnviarAsync<T>(HttpMethod metodo, string ruta, T cuerpo, string errorGenerico)
    {
        try
        {
            using var peticion = await RutaRepartoClient.CrearPeticionAsync(metodo, ruta);
            peticion.Content = JsonContent.Create(cuerpo);
            using var respuesta = await RutaRepartoClient.Api.SendAsync(peticion);
            if (respuesta.IsSuccessStatusCode)
                return null;

            return respuesta.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "Vuelve a iniciar sesión.",
                HttpStatusCode.Forbidden => "Solo el administrador puede hacer esto.",
                _ => await LeerProblemaAsync(respuesta, CancellationToken.None) ?? errorGenerico
            };
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            return MensajeError(error);
        }
    }

    private static async Task<string?> LeerProblemaAsync(HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        try
        {
            return (await respuesta.Content.ReadFromJsonAsync<RutaRepartoClient.Problema>(cancellationToken))?.Detail;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
