using System.Net;
using System.Net.Http.Json;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class LoginPage : ContentPage
{
    // Un único HttpClient para toda la pantalla, apuntando a nuestra API.
    private static readonly HttpClient _http = new() { BaseAddress = new Uri(Constantes.UrlApi), Timeout = TimeSpan.FromSeconds(35) };

    public LoginPage()
    {
        InitializeComponent();
    }

    // Se ejecuta al pulsar el botón "Entrar" (Clicked="OnEntrarClicked" en el XAML).
    private async void OnEntrarClicked(object? sender, EventArgs e)
    {
        if (!EntrarButton.IsEnabled) return;
        ErrorAviso.IsVisible = false;

        // 1. Comprobar que ha escrito algo
        if (string.IsNullOrWhiteSpace(EmailEntry.Text) || string.IsNullOrWhiteSpace(PasswordEntry.Text))
        {
            MostrarError("Escribe tu correo y tu contraseña.");
            return;
        }

        // 2. Bloquear el botón y enseñar la ruedecita mientras esperamos
        EntrarButton.IsEnabled = false;
        Cargando.IsRunning = true;

        try
        {
            // 3. Enviar el email y la contraseña a la API: POST api/auth/login
            var peticion = new LoginRequest
            {
                Email = EmailEntry.Text.Trim(),
                Password = PasswordEntry.Text
            };
            using var respuesta = await _http.PostAsJsonAsync("api/auth/login", peticion);

            // 4. Si la API dice 401, los datos están mal
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                MostrarError("Correo o contraseña incorrectos.");
                return;
            }
            if (!respuesta.IsSuccessStatusCode)
            {
                // Si la API explica el problema (por ejemplo, que no hay base de datos), se enseña su mensaje
                var problema = await LeerProblemaAsync(respuesta);
                MostrarError(problema ?? "El servidor ha dado un error. Inténtalo de nuevo.");
                return;
            }

            // 5. Login correcto: leer la respuesta y guardar el token en el almacén seguro del móvil
            var datos = await respuesta.Content.ReadFromJsonAsync<LoginResponse>();
            if (datos is null || string.IsNullOrWhiteSpace(datos.Token) ||
                datos.Rol is not (Roles.Administrador or Roles.PuntoRecogida or Roles.Repartidor))
            {
                MostrarError("Sesión no válida. Vuelve a intentarlo.");
                return;
            }
            await SecureStorage.SetAsync("token", datos.Token);
            Preferences.Set("nombre", datos.Nombre);
            Preferences.Set("rol", datos.Rol); // "Administrador" o "Repartidor"
            Preferences.Set("email", peticion.Email); // Para enseñarlo en el Perfil

            // 6. Ir a la primera pestaña de su rol ("//" = sustituye la pantalla, no se puede volver atrás):
            //    el administrador, al mapa con todas las rutas; el repartidor, al resumen de su ruta;
            //    el punto de recogida, a sus paquetes.
            PasswordEntry.Text = "";
            await Shell.Current.GoToAsync(datos.Rol switch
            {
                Roles.Administrador => "//rutas",
                Roles.PuntoRecogida => "//paquetes",
                _ => "//inicio"
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            MostrarError("No hay respuesta del servidor. Comprueba tu conexión y vuelve a intentarlo.");
        }
        catch (Exception)
        {
            MostrarError("No se pudo iniciar la sesión. Inténtalo de nuevo.");
        }
        finally
        {
            // 7. Pase lo que pase, volver a dejar el botón usable
            EntrarButton.IsEnabled = true;
            Cargando.IsRunning = false;
        }
    }

    // Lee el campo "detail" de un error de la API (formato ProblemDetails). null si no lo hay.
    private static async Task<string?> LeerProblemaAsync(HttpResponseMessage respuesta)
    {
        try
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
            return string.IsNullOrWhiteSpace(problema?.Detail) ? null : problema.Detail;
        }
        catch (Exception)
        {
            return null; // La respuesta no era JSON
        }
    }

    private record Problema(string? Detail);

    private void MostrarError(string mensaje)
    {
        ErrorAviso.Texto = mensaje;
        ErrorAviso.IsVisible = true;
    }
}
