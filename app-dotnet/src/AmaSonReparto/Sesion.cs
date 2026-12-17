namespace AmaSonReparto;

// Cerrar la sesión: lo usan la cabecera y la pantalla de la cuenta.
public static class Sesion
{
    public static async Task CerrarAsync()
    {
        if (!await Shell.Current.DisplayAlertAsync("Cerrar sesión", "¿Quieres cerrar tu sesión en este dispositivo?",
                "Cerrar sesión", "Cancelar"))
            return;

        // Borrar el token y los datos guardados, y volver al login
        SecureStorage.Remove("token");
        Preferences.Remove("nombre");
        Preferences.Remove("rol");
        Preferences.Remove("email");
        await Shell.Current.GoToAsync("//login");
    }
}
