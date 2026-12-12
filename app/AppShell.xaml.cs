using Funka.Pages;
using Funka.Services;

namespace Funka;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		// Page changes in the prototype are instant: call GoToAsync(route, false).
		Routing.RegisterRoute("confirm", typeof(ConfirmOrderPage));
		Routing.RegisterRoute("receipt", typeof(ReceiptPage));
		Routing.RegisterRoute("product-editor", typeof(ProductEditorPage)); // Admin Edit / Add Product
		Navigating += OnShellNavigating;
#if DEBUG
		Loaded += async (s, e) => await DebugScreens.Open(); // design comparison only
#endif
	}

	private async void OnShellNavigating(object? sender, ShellNavigatingEventArgs e)
	{
		string target = e.Target?.Location?.OriginalString ?? "";
		if (target == "" || target.Contains("login", StringComparison.OrdinalIgnoreCase))
			return;

		// Block unauthenticated navigation to any protected Cashier or Admin route
		if (!InputGuard.IsAuthenticated)
		{
			e.Cancel();
			await Dispatcher.DispatchAsync(async () => await GoToAsync("//login", false));
			return;
		}

		// Enforce RBAC: only Admin accounts can open Admin tabs or Product Editor
		bool isAdminRoute = target.Contains("admin-", StringComparison.OrdinalIgnoreCase)
		                 || target.Contains("product-editor", StringComparison.OrdinalIgnoreCase);
		if (isAdminRoute && !InputGuard.IsAdmin)
		{
			e.Cancel();
			await Dispatcher.DispatchAsync(async () => await GoToAsync("//home", false));
		}
	}
}
