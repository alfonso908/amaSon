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
		return new Window(new AppShell());
	}
}