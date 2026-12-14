using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class NuevoPuntoPage : ContentPage
{
    private const int LongitudMinimaPassword = 8; // La misma que exige la API

    private readonly Func<Task> _alCrear;   // Para que la lista se recargue
    private bool _enviando;

    public NuevoPuntoPage(Func<Task> alCrear)
    {
        InitializeComponent();
        _alCrear = alCrear;
    }

    private async void OnCrearClicked(object? sender, EventArgs e)
    {
        if (_enviando)
            return;

        ErrorBorder.IsVisible = false;
        var nuevo = new NuevoPuntoRequest
        {
            Nombre = Texto(NombreEntry),
            Cif = Texto(CifEntry),
            Direccion = Texto(DireccionEntry),
            CodigoPostal = Texto(CodigoPostalEntry),
            Ciudad = Texto(CiudadEntry),
            Horario = Texto(HorarioEntry),
            Telefono = Texto(TelefonoEntry),
            Email = Texto(EmailEntry),
            Password = PasswordEntry.Text ?? ""
        };

        // Lo básico se comprueba aquí para avisar antes; la API lo vuelve a comprobar todo.
        if (nuevo.Nombre == "" || nuevo.Cif == "" || nuevo.Direccion == "" || nuevo.CodigoPostal == ""
            || nuevo.Ciudad == "" || nuevo.Email == "" || nuevo.Password == "")
        {
            MostrarError("Rellena el nombre, el CIF, la dirección completa, el email y la contraseña.");
            return;
        }
        if (nuevo.CodigoPostal.Length != 5 || !nuevo.CodigoPostal.All(char.IsAsciiDigit))
        {
            MostrarError("El código postal tiene que tener 5 números.");
            return;
        }
        if (!nuevo.Email.Contains('@'))
        {
            MostrarError("Escribe un email válido.");
            return;
        }
        if (nuevo.Password.Length < LongitudMinimaPassword)
        {
            MostrarError($"La contraseña debe tener al menos {LongitudMinimaPassword} caracteres.");
            return;
        }

        _enviando = true;
        CrearButton.IsEnabled = CancelarButton.IsEnabled = false;
        Cargando.IsRunning = true;
        try
        {
            var error = await AdminClient.CrearPuntoAsync(nuevo);
            if (error is not null)
            {
                MostrarError(error);
                return;
            }

            PasswordEntry.Text = "";
            await Navigation.PopModalAsync();
            await _alCrear();
        }
        finally
        {
            _enviando = false;
            CrearButton.IsEnabled = CancelarButton.IsEnabled = true;
            Cargando.IsRunning = false;
        }
    }

    private async void OnCancelarClicked(object? sender, EventArgs e) => await Navigation.PopModalAsync();

    private static string Texto(Entry entry) => entry.Text?.Trim() ?? "";

    private void MostrarError(string mensaje)
    {
        ErrorLabel.Text = mensaje;
        ErrorBorder.IsVisible = true;
    }
}
