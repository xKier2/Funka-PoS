using Funka.Pages;
using Funka.Services;

namespace Funka;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();

		Routing.RegisterRoute("confirm", typeof(ConfirmOrderPage));
		Routing.RegisterRoute("receipt", typeof(ReceiptPage));
		Routing.RegisterRoute("product-editor", typeof(ProductEditorPage));
		Navigating += OnShellNavigating;
#if DEBUG
		Loaded += async (s, e) => await DebugScreens.Open();
#endif
	}

	private async void OnShellNavigating(object? sender, ShellNavigatingEventArgs e)
	{
		string target = e.Target?.Location?.OriginalString ?? "";
		if (target == "" || target.Contains("login", StringComparison.OrdinalIgnoreCase))
			return;

		if (!InputGuard.IsAuthenticated)
		{
			e.Cancel();
			await Dispatcher.DispatchAsync(async () => await GoToAsync("//login", false));
			return;
		}

		bool isAdminRoute = target.Contains("admin-", StringComparison.OrdinalIgnoreCase)
		                 || target.Contains("product-editor", StringComparison.OrdinalIgnoreCase);
		if (isAdminRoute && !InputGuard.IsAdmin)
		{
			e.Cancel();
			await Dispatcher.DispatchAsync(async () => await GoToAsync("//home", false));
		}
	}
}
