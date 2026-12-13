using System.Globalization;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class AdminRevenuePage : ContentPage
{

	string currentPeriod = "today";

	DateTime fromDate = DateTime.Today;
	DateTime toDate = DateTime.Today;
	List<Orders> paidOrders = new List<Orders>();
	decimal vatRate = 0.12m;

	const double RowHeight = 39;
	const double RowStep = 64;

	public AdminRevenuePage()
	{
		InitializeComponent();
	}

	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		if (!InputGuard.IsAdmin)
		{
			await Shell.Current.GoToAsync("//login", false);
			return;
		}

		await ShowRevenue();
	}

	private async Task ShowRevenue()
	{
		try
		{
			toDate = DateTime.Today;
			if (currentPeriod == "week")
			{

				int daysSinceMonday = ((int)toDate.DayOfWeek + 6) % 7;
				fromDate = toDate.AddDays(-daysSinceMonday);
			}
			else if (currentPeriod == "month")
				fromDate = new DateTime(toDate.Year, toDate.Month, 1);
			else
				fromDate = toDate;

			paidOrders = await App.Db.GetPaidOrders(fromDate, toDate);
			PosSettings? settings = await App.Db.GetSettings();
			if (settings != null)
				vatRate = settings.VatRate;

			decimal total = 0, vat = 0, cash = 0, qrph = 0;
			int cashCount = 0, qrphCount = 0;
			foreach (Orders order in paidOrders)
			{
				total += order.TotalAmount;
				vat += order.VatAmount;
				if (order.PaymentMethod == "Cash")
				{
					cash += order.TotalAmount;
					cashCount++;
				}
				else
				{
					qrph += order.TotalAmount;
					qrphCount++;
				}
			}
			decimal average = paidOrders.Count > 0 ? total / paidOrders.Count : 0;

			int cashPercent = 0, qrphPercent = 0;
			if (total > 0)
			{
				cashPercent = (int)Math.Round(cash * 100 / total, MidpointRounding.AwayFromZero);
				qrphPercent = 100 - cashPercent;
			}

			rangeLabel.Text = "TOTAL EARNINGS • " + RangeText().ToUpperInvariant();
			totalLabel.Text = Money(total);
			avgLabel.Text = Money(average);
			vatLabel.Text = Money(vat);
			vatCaption.Text = $"VAT ({(vatRate * 100).ToString("0.##", CultureInfo.InvariantCulture)}%)";

			cashAmountLabel.Text = Money(cash);
			cashCountLabel.Text = $"{OrdersText(cashCount)} • {cashPercent}%";
			qrphAmountLabel.Text = Money(qrph);
			qrphCountLabel.Text = $"{OrdersText(qrphCount)} • {qrphPercent}%";

			paidCountLabel.Text = paidOrders.Count == 1 ? "1 paid order" : $"{paidOrders.Count} paid orders";

			List<RevenueRow> rows = new List<RevenueRow>();
			foreach (Orders order in paidOrders)
				rows.Add(MakeRow(order, rows.Count > 0));

			orderList.ItemsSource = rows;

			orderList.HeightRequest = rows.Count == 0 ? 0 : RowHeight + RowStep * (rows.Count - 1);
			orderList.IsVisible = rows.Count > 0;
			emptyLabel.IsVisible = rows.Count == 0;

			exportButton.Unfocus();
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[AdminRevenuePage.ShowRevenue] {ex}");
			await DisplayAlertAsync("Error", "Could not load the revenue.", "OK");
		}
	}

	private RevenueRow MakeRow(Orders order, bool showDivider)
	{
		DateTime paidAt = InputGuard.ParseIsoOrFallback(order.CreatedAt);
		string items = order.ItemCount == 1 ? "1 item" : $"{order.ItemCount} items";
		bool isCash = order.PaymentMethod == "Cash";

		string when = paidAt.ToString("h:mm tt", CultureInfo.InvariantCulture);
		if (currentPeriod != "today")
			when = paidAt.ToString("MMM d", CultureInfo.InvariantCulture) + ", " + when;

		RevenueRow row = new RevenueRow();
		row.OrderNumber = order.OrderNumber;
		row.PaymentMethod = order.PaymentMethod;
		row.Meta = $"{when} • {order.OrderType} • {items}";
		row.AmountText = "+" + Money(order.TotalAmount);
		row.AmountColor = Res(isCash ? "Success" : "Coral");
		row.TagBackground = Res(isCash ? "SuccessSoft" : "CoralSoft");
		row.ShowDivider = showDivider;
		return row;
	}

	private string RangeText()
	{
		CultureInfo inv = CultureInfo.InvariantCulture;
		if (fromDate == toDate)
			return toDate.ToString("MMM d, yyyy", inv);
		if (fromDate.Year != toDate.Year)
			return fromDate.ToString("MMM d, yyyy", inv) + " – " + toDate.ToString("MMM d, yyyy", inv);
		return fromDate.ToString("MMM d", inv) + " – " + toDate.ToString("MMM d, yyyy", inv);
	}

	private string OrdersText(int count)
	{
		return count == 1 ? "1 order" : $"{count} orders";
	}

	private string Money(decimal amount)
	{
		return "₱" + amount.ToString("N2", CultureInfo.InvariantCulture);
	}

	private async void OnPeriodClicked(object sender, EventArgs e)
	{
		string period = (string)((Button)sender).CommandParameter;
		await SelectPeriod(period);
	}

	private async Task SelectPeriod(string period)
	{
		currentPeriod = period;
		SetTabLook(0, todayTab, todayLabel, period == "today");
		SetTabLook(1, weekTab, weekLabel, period == "week");
		SetTabLook(2, monthTab, monthLabel, period == "month");
		await ShowRevenue();
	}

	private void SetTabLook(int column, Border tab, Label label, bool active)
	{
		periodGrid.ColumnDefinitions[column].Width = new GridLength(active ? 119.67 : 117.67, GridUnitType.Star);
		tab.HeightRequest = active ? 34 : 32;
		tab.BackgroundColor = active ? Res("BgSurface") : Colors.Transparent;
		tab.Stroke = active ? Res("CoralBorder") : Colors.Transparent;
		label.FontFamily = active ? "PoppinsSemiBold" : "PoppinsMedium";
		label.TextColor = Res(active ? "Coral" : "InkSecondary");
	}

	private async void OnExportClicked(object sender, EventArgs e)
	{
		try
		{
			decimal total = 0, vat = 0, cash = 0, qrph = 0;
			int cashCount = 0, qrphCount = 0;
			foreach (Orders order in paidOrders)
			{
				total += order.TotalAmount;
				vat += order.VatAmount;
				if (order.PaymentMethod == "Cash")
				{
					cash += order.TotalAmount;
					cashCount++;
				}
				else
				{
					qrph += order.TotalAmount;
					qrphCount++;
				}
			}
			decimal average = paidOrders.Count > 0 ? total / paidOrders.Count : 0;

			string summary =
				$"Period: {RangeText()}\n" +
				$"Paid orders: {paidOrders.Count}\n" +
				$"Total earnings: {Money(total)}\n" +
				$"Average per order: {Money(average)}\n" +
				$"{vatCaption.Text}: {Money(vat)}\n" +
				$"Cash: {Money(cash)} ({cashCount})\n" +
				$"QRPh: {Money(qrph)} ({qrphCount})";

			await DisplayAlertAsync("Revenue Summary", summary, "OK");
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[AdminRevenuePage.OnExportClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not build the revenue summary.", "OK");
		}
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

	private async void OnSignOutClicked(object sender, EventArgs e)
	{
		await ShowSignOut(true);
	}

	private async Task ShowSignOut(bool animate)
	{
		signOutLayer.Opacity = animate ? 0 : 1;
		signOutLayer.IsVisible = true;
		if (animate)
			await signOutLayer.FadeTo(1, Motion.Dissolve, Motion.InOut);
	}

	private void OnCloseSignOutClicked(object sender, EventArgs e)
	{
		signOutLayer.IsVisible = false;
	}

	private async void OnConfirmSignOutClicked(object sender, EventArgs e)
	{
		signOutLayer.IsVisible = false;
		try
		{
			await App.Order.SignOut();
			await Shell.Current.GoToAsync("//login", false);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[AdminRevenuePage.OnConfirmSignOutClicked] {ex}");
			await DisplayAlertAsync("Sign Out", "Could not complete sign-out.", "OK");
		}
	}

#if DEBUG

	public async Task DebugShow(string state)
	{
		if (state == "week" || state == "month")
			await SelectPeriod(state);

		if (state == "signout")
			await ShowSignOut(false);

		exportButton.Unfocus();
		signOutCancelButton.Unfocus();
	}
#endif
}

public class RevenueRow
{
	public string OrderNumber { get; set; } = "";
	public string PaymentMethod { get; set; } = "";
	public string Meta { get; set; } = "";
	public string AmountText { get; set; } = "";
	public Color AmountColor { get; set; } = Colors.Transparent;
	public Color TagBackground { get; set; } = Colors.Transparent;
	public bool ShowDivider { get; set; }
}
