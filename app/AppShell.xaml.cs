using Funka.Pages;

namespace Funka;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		// Page changes in the prototype are instant: call GoToAsync(route, false).
		Routing.RegisterRoute("confirm", typeof(ConfirmOrderPage));
		Routing.RegisterRoute("receipt", typeof(ReceiptPage));
#if DEBUG
		Loaded += async (s, e) => await DebugScreens.Open(); // design comparison only
#endif
	}
}
