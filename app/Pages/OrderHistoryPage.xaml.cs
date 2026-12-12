using System.Globalization;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class OrderHistoryPage : ContentPage
{
	// Selected payment chip: "All", "Cash" or "QRPh" (E-Payment)
	string currentPayment = "All";

	public OrderHistoryPage()
	{
		InitializeComponent();
	}

	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		if (!InputGuard.IsAuthenticated)
		{
			await Shell.Current.GoToAsync("//login", false);
			return;
		}
		try
		{
			// New orders may have been paid since the page was last shown
			await ShowOrders();
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[OrderHistoryPage.OnNavigatedTo] {ex}");
			await DisplayAlertAsync("Order History", "Could not load today's orders.", "OK");
		}
	}

	// Reads today's orders and the chip counts from SQLite and fills the list
	private async Task ShowOrders()
	{
		SalesSummary all = await App.Db.GetTodaySales("All");
		SalesSummary cash = await App.Db.GetTodaySales("Cash");
		SalesSummary qrph = await App.Db.GetTodaySales("QRPh");

		subtitleLabel.Text = all.OrderCount == 1
			? "Today • 1 completed order"
			: $"Today • {all.OrderCount} completed orders";
		chipAllLabel.Text = $"All ({all.OrderCount})";
		chipCashLabel.Text = $"Cash ({cash.OrderCount})";
		chipQrphLabel.Text = $"E-Payment ({qrph.OrderCount})";

		string search = searchEntry.Text ?? "";
		List<Orders> orders = await App.Db.GetOrders(currentPayment, search);

		List<OrderCard> cards = new List<OrderCard>();
		foreach (Orders order in orders)
			cards.Add(MakeCard(order));

		orderList.ItemsSource = cards;
		emptyLabel.Text = search.Trim() != "" ? "No orders match your search" : "No orders yet today";
		emptyLabel.IsVisible = cards.Count == 0;
	}

	// Turns one Orders row into the texts and colors one card shows
	private OrderCard MakeCard(Orders order)
	{
		DateTime paidAt = InputGuard.ParseIsoOrFallback(order.CreatedAt);
		string items = order.ItemCount == 1 ? "1 item" : $"{order.ItemCount} items";
		bool isCash = order.PaymentMethod == "Cash";

		OrderCard card = new OrderCard();
		card.Id = order.Id;
		card.Title = "Order " + order.OrderNumber;
		card.OrderType = order.OrderType;
		card.PaymentMethod = order.PaymentMethod;
		card.BadgeIcon = isCash ? "ic_banknote_success.png" : "ic_qrcode_coral.png";
		card.BadgeColor = Res(isCash ? "Success" : "Coral");
		card.BadgeBackground = Res(isCash ? "SuccessSoft" : "CoralSoft");
		card.Meta = paidAt.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) + " • "
			+ paidAt.ToString("h:mm tt", CultureInfo.InvariantCulture) + "  •  " + items;
		card.Summary = order.ItemsSummarySnapshot;
		card.TotalText = $"₱{order.TotalAmount:N2}";
		return card;
	}

	private async void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		await ShowOrders();
	}

	private async void OnChipClicked(object sender, EventArgs e)
	{
		string payment = (string)((Button)sender).CommandParameter;
		await SelectChip(payment);
	}

	private async Task SelectChip(string payment)
	{
		currentPayment = payment;
		SetChipLook(chipAll, chipAllLabel, payment == "All");
		SetChipLook(chipCash, chipCashLabel, payment == "Cash");
		SetChipLook(chipQrph, chipQrphLabel, payment == "QRPh");
		await ShowOrders();
	}

	// Selected chip: coral outline on coral-soft, SemiBold coral text. Others: surface, default border.
	private void SetChipLook(Border chip, Label label, bool active)
	{
		chip.BackgroundColor = Res(active ? "CoralSoft" : "BgSurface");
		chip.Stroke = Res(active ? "Coral" : "BorderDefault");
		label.FontFamily = active ? "PoppinsSemiBold" : "PoppinsMedium";
		label.TextColor = Res(active ? "Coral" : "InkSecondary");
	}

	private async void OnViewReceiptClicked(object sender, EventArgs e)
	{
		OrderCard card = (OrderCard)((Button)sender).CommandParameter;
		App.Order.ReceiptOrderId = card.Id;
		App.Order.ReceiptFromHistory = true;
		await Shell.Current.GoToAsync("receipt", false);
	}

	// Bottom navbar: Home / Settings tabs
	private async void OnTabClicked(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		await Shell.Current.GoToAsync((string)button.CommandParameter, false);
	}

	private Color Res(string key)
	{
		return (Color)Application.Current!.Resources[key];
	}

#if DEBUG
	// Design comparison only (DebugScreens): "Cash" or "QRPh" selects that filter chip.
	public async Task DebugShow(string state)
	{
		if (state == "Cash" || state == "QRPh")
			await SelectChip(state);
		// Without a real tap Windows hands keyboard focus to the search box; keep the capture clean
		searchEntry.Unfocus();
	}
#endif
}

// What one order card shows (built from an Orders row in MakeCard)
public class OrderCard
{
	public int Id { get; set; }
	public string Title { get; set; } = "";          // "Order #FNK-0042"
	public string OrderType { get; set; } = "";      // "Dine-In" / "Takeout"
	public string PaymentMethod { get; set; } = "";  // "QRPh" / "Cash"
	public string BadgeIcon { get; set; } = "";
	public Color BadgeColor { get; set; } = Colors.Transparent;
	public Color BadgeBackground { get; set; } = Colors.Transparent;
	public string Meta { get; set; } = "";           // "Dec 11, 2026 • 2:35 PM  •  2 items"
	public string Summary { get; set; } = "";        // "1× Hot Pot · 1× Milk Tea"
	public string TotalText { get; set; } = "";      // "₱590.00"
}
