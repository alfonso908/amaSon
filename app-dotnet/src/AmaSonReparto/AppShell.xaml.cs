namespace AmaSonReparto;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		// Se apunta cada pestaña visitada, para poder volver a la anterior (ver Volver)
		Navigated += (_, _) => Volver.Registrar(this);
	}

	// Botón "atrás" de Android: hace lo mismo que el botón ← de la pantalla.
	// Si no hay adónde volver, se deja que Android haga lo de siempre (salir de la app).
	protected override bool OnBackButtonPressed()
	{
		var pagina = CurrentPage;
		if (pagina is null || pagina.Navigation.ModalStack.Count > 0 || pagina.Navigation.NavigationStack.Count > 1)
			return base.OnBackButtonPressed();

		if (!Volver.PuedeVolver(pagina))
			return base.OnBackButtonPressed();

		Dispatcher.Dispatch(async () => await Volver.VolverAsync(pagina));
		return true;
	}
}
