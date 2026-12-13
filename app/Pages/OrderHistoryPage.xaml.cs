using System.Globalization;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class OrderHistoryPage : ContentPage
{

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

			await ShowOrders();
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[OrderHistoryPage.OnNavigatedTo] {ex}");
			await DisplayAlertAsync("Order History", "Could not load today's orders.", "OK");
		}
	}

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

	public async Task DebugShow(string state)
	{
		if (state == "Cash" || state == "QRPh")
			await SelectChip(state);

		searchEntry.Unfocus();
	}
#endif
}

public class OrderCard
{
	public int Id { get; set; }
	public string Title { get; set; } = "";
	public string OrderType { get; set; } = "";
	public string PaymentMethod { get; set; } = "";
	public string BadgeIcon { get; set; } = "";
	public Color BadgeColor { get; set; } = Colors.Transparent;
	public Color BadgeBackground { get; set; } = Colors.Transparent;
	public string Meta { get; set; } = "";
	public string Summary { get; set; } = "";
	public string TotalText { get; set; } = "";
}
