using Funka.Pages;

namespace Funka;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute("confirm", typeof(ConfirmOrderPage));
		Routing.RegisterRoute("receipt", typeof(ReceiptPage));
	}
}

