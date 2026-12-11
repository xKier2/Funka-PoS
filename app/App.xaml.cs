using Funka.Data;
using Funka.Services;

namespace Funka;

public partial class App : Application
{
	// Shared by every page, like App.StudentRepo in the SQLite lab.
	public static OrderService Order { get; private set; } = new OrderService();
	public static FunkaDatabase Db { get; private set; } = null!;

	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Light; // design is light-mode only

		string dbPath = Path.Combine(FileSystem.AppDataDirectory, "funka_pos.db3");
#if DEBUG
		dbPath = DebugScreens.DatabasePath ?? dbPath; // lets screen captures use their own database
#endif
		Db = new FunkaDatabase(dbPath);
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell()) { Title = "Funka" };
#if WINDOWS || MACCATALYST
		// Desktop preview at the Figma frame size (411 x 823).
		window.Width = 411 + 16;
		window.Height = 823 + 40; // +40: title bar and frame (39 left the content 822 tall)
#endif
		return window;
	}
}
