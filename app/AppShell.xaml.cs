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
		Routing.RegisterRoute("product-editor", typeof(ProductEditorPage)); // Admin Edit / Add Product
#if DEBUG
		Loaded += async (s, e) => await DebugScreens.Open(); // design comparison only
#endif
	}
}
