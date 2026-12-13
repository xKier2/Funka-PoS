using Funka.Data;
using Funka.Services;

namespace Funka;

public partial class App : Application
{
	public static OrderService Order { get; private set; } = new OrderService();
	public static FunkaDatabase Db { get; private set; } = null!;

	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Light;

		string dbPath = Path.Combine(FileSystem.AppDataDirectory, "funka_pos.db3");
		Db = new FunkaDatabase(dbPath);
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell()) { Title = "Funka" };
#if WINDOWS || MACCATALYST
#endif
		return window;
	}
}

