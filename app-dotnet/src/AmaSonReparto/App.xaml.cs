namespace AmaSonReparto;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();

		// Siempre tema claro, aunque el móvil esté en modo oscuro (nuestra paleta es clara).
		UserAppTheme = AppTheme.Light;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var ventana = new Window(new AppShell());
#if WINDOWS
		// La app es para móvil: en el PC (solo para probar) la ventana tiene el tamaño
		// de un Android pequeño, para ver las pantallas como en el teléfono.
		ventana.Width = 360;
		ventana.Height = 720;
		ventana.Y = 8;   // Arriba del todo, para que la barra de tareas no tape la parte de abajo
#endif
		return ventana;
	}
}