using System.Globalization;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public class ConfirmLine
{
	public ActiveCartItems Line { get; set; } = null!;
	public string Name { get; set; } = "";
	public string Image { get; set; } = "";
	public string Descriptor { get; set; } = "";
	public string TotalText { get; set; } = "";
	public bool ShowDivider { get; set; }
}

public partial class ConfirmOrderPage : ContentPage
{

	decimal cashReceived = 0;
	decimal roundAmount = 0;
	decimal bigAmount = 0;

	public ConfirmOrderPage()
	{
		InitializeComponent();
	}

	private Color Token(string key)
	{
		return (Color)Application.Current!.Resources[key];
	}

	private string Money(decimal amount)
	{
		return "₱" + amount.ToString("#,0.00", CultureInfo.InvariantCulture);
	}

	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		await App.Order.Refresh();

		Backdrop.IsVisible = false;
		QrPopup.IsVisible = false;
		SuccessScreen.IsVisible = false;
		RefEntry.Text = "";

		OrderIdLabel.Text = App.Order.OrderId;
		RefreshOrderType();
		RefreshLines();
		RefreshPayment();
	}

	private void RefreshLines()
	{
		var rows = new List<ConfirmLine>();
		foreach (var line in App.Order.Cart)
		{
			rows.Add(new ConfirmLine
			{
				Line = line,
				Name = line.ItemNameSnapshot,
				Image = line.ImageKeySnapshot,
				Descriptor = $"{line.Quantity}× • {line.OptionsSummary}",
				TotalText = Money(line.LineTotal),
				ShowDivider = rows.Count > 0,
			});
		}

		LinesView.ItemsSource = rows;

		LinesView.HeightRequest = rows.Count == 0 ? 0 : 38 + (rows.Count - 1) * 59;

		ItemsTitleLabel.Text = $"Order Items ({App.Order.ItemCount})";
		SubtotalLabel.Text = Money(App.Order.Total);
		VatLabel.Text = Money(App.Order.Vat);
		TotalLabel.Text = Money(App.Order.Total);
	}

	private async void OnRemoveClicked(object sender, EventArgs e)
	{
		var row = (ConfirmLine)((ImageButton)sender).CommandParameter;
		await App.Order.Remove(row.Line);

		if (App.Order.Cart.Count == 0)
		{
			await Shell.Current.GoToAsync("..", false);
			return;
		}

		RefreshLines();
		SetupCashChips();
	}

	private async void OnBackClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("..", false);
	}

	private void OnDineInClicked(object sender, EventArgs e)
	{
		App.Order.Type = OrderType.DineIn;
		RefreshOrderType();
	}

	private void OnTakeoutClicked(object sender, EventArgs e)
	{
		App.Order.Type = OrderType.Takeout;
		RefreshOrderType();
	}

	private void RefreshOrderType()
	{
		bool dineIn = App.Order.Type == OrderType.DineIn;
		SetTab(DineInTab, DineInLabel, dineIn);
		SetTab(TakeoutTab, TakeoutLabel, !dineIn);
	}

	private void SetTab(Border tab, Label label, bool selected)
	{
		if (selected)
		{
			tab.BackgroundColor = Token("BgSurface");
			tab.Stroke = Token("CoralBorder");
			label.TextColor = Token("Coral");
			label.FontFamily = "PoppinsSemiBold";
		}
		else
		{
			tab.BackgroundColor = Colors.Transparent;
			tab.Stroke = Colors.Transparent;
			label.TextColor = Token("InkSecondary");
			label.FontFamily = "PoppinsMedium";
		}
	}

	private void OnQrphOptionClicked(object sender, EventArgs e)
	{
		App.Order.Payment = PaymentMethod.QRPh;
		RefreshPayment();
	}

	private void OnCashOptionClicked(object sender, EventArgs e)
	{
		App.Order.Payment = PaymentMethod.Cash;
		RefreshPayment();
	}

	private void RefreshPayment()
	{
		bool qr = App.Order.Payment == PaymentMethod.QRPh;

		SetOption(QrphOption, QrphBadge, QrphRadioOn, QrphRadioOff, qr);
		SetOption(CashOption, CashBadge, CashRadioOn, CashRadioOff, !qr);
		CashIcon.Source = qr ? "ic_banknote_ink2.png" : "ic_banknote_coral.png";

		CashCard.IsVisible = !qr;
		if (qr)
		{
			CtaIcon.Source = "ic_qrcode_light.png";
			CtaLabel.Text = "Generate QR";
		}
		else
		{
			CtaIcon.Source = "ic_check_light.png";
			CtaLabel.Text = "Confirm Cash Payment";
			SetupCashChips();
		}
	}

	private void SetOption(Border option, Border badge, Border radioOn, Border radioOff, bool selected)
	{
		if (selected)
		{
			option.BackgroundColor = Token("CoralSoft");
			option.Stroke = Token("Coral");
			option.StrokeThickness = 1.5;
			badge.BackgroundColor = Token("BgSurface");
		}
		else
		{
			option.BackgroundColor = Token("BgSurface");
			option.Stroke = Token("BorderDefault");
			option.StrokeThickness = 1;
			badge.BackgroundColor = Token("BgCanvas");
		}
		radioOn.IsVisible = selected;
		radioOff.IsVisible = !selected;
	}

	private void SetupCashChips()
	{
		decimal total = App.Order.Total;
		roundAmount = Math.Ceiling(total / 100m) * 100m;
		if (roundAmount == total)
			roundAmount += 100m;
		bigAmount = Math.Ceiling(roundAmount / 500m) * 500m;
		if (bigAmount == roundAmount)
			bigAmount += 500m;

		RoundLabel.Text = "₱" + roundAmount.ToString("#,0", CultureInfo.InvariantCulture);
		BigLabel.Text = "₱" + bigAmount.ToString("#,0", CultureInfo.InvariantCulture);

		CashEntry.Text = Money(bigAmount);
		RefreshCash();
	}

	private void OnExactClicked(object sender, EventArgs e)
	{
		CashEntry.Text = Money(App.Order.Total);
	}

	private void OnRoundClicked(object sender, EventArgs e)
	{
		CashEntry.Text = Money(roundAmount);
	}

	private void OnBigClicked(object sender, EventArgs e)
	{
		CashEntry.Text = Money(bigAmount);
	}

	private void OnCashTextChanged(object sender, TextChangedEventArgs e)
	{
		RefreshCash();
	}

	private void RefreshCash()
	{
		string text = (CashEntry.Text ?? "").Replace("₱", "").Replace(",", "").Trim();
		if (!decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out cashReceived) || cashReceived < 0)
			cashReceived = 0m;

		decimal change = cashReceived - App.Order.Total;
		ChangeLabel.Text = Money(change < 0 ? 0 : change);

		SetChip(ExactChip, ExactLabel, cashReceived == App.Order.Total);
		SetChip(RoundChip, RoundLabel, cashReceived == roundAmount);
		SetChip(BigChip, BigLabel, cashReceived == bigAmount);
	}

	private void SetChip(Border chip, Label label, bool selected)
	{
		if (selected)
		{
			chip.BackgroundColor = Token("CoralSoft");
			chip.Stroke = Token("Coral");
			label.TextColor = Token("Coral");
			label.FontFamily = "PoppinsSemiBold";
		}
		else
		{
			chip.BackgroundColor = Token("BgCanvas");
			chip.Stroke = Token("BorderDefault");
			label.TextColor = Token("InkSecondary");
			label.FontFamily = "PoppinsMedium";
		}
	}

	private async void OnCtaClicked(object sender, EventArgs e)
	{
		if (App.Order.Payment == PaymentMethod.QRPh)
		{

			if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
			{
				await DisplayAlertAsync("No Internet", "QRPh needs an internet connection. Please use Cash instead.", "OK");
				return;
			}

			OpenQrPopup();
		}
		else
		{
			if (cashReceived < App.Order.Total)
			{
				await DisplayAlertAsync("Cash Payment", "Cash received is less than the total amount.", "OK");
				return;
			}
			await PayAndShowSuccess("");
		}
	}

	private void OpenQrPopup()
	{
		QrAmountLabel.Text = Money(App.Order.Total);
		QrMerchantLabel.Text = $"Order {App.Order.OrderId} • Funka";
		RefEntry.Text = "";
		ShowPopup(QrPopup);
	}

	private void ShowPopup(View popup)
	{
		Backdrop.Opacity = 1;
		popup.Opacity = 1;
		Backdrop.IsVisible = true;
		popup.IsVisible = true;
	}

	private void OnCloseQrClicked(object sender, EventArgs e)
	{
		QrPopup.IsVisible = false;
		Backdrop.IsVisible = false;
	}

	private async void OnConfirmQrClicked(object sender, EventArgs e)
	{
		await PayAndShowSuccess((RefEntry.Text ?? "").Trim());
	}

	private async Task PayAndShowSuccess(string reference)
	{
		if (reference == "")
			reference = new Random().Next(100000, 1000000).ToString();

		App.Order.Reference = reference;
		App.Order.AmountTendered = App.Order.Payment == PaymentMethod.Cash ? cashReceived : 0;

		Orders? order = await App.Order.Checkout();
		if (order == null)
		{
			await DisplayAlertAsync("Error", App.Db.StatusMessage, "OK");
			return;
		}

		if (App.Order.AutoOpenReceipt)
		{
			QrPopup.IsVisible = false;
			Backdrop.IsVisible = false;
			await Shell.Current.GoToAsync("receipt", false);
			return;
		}

		SuccessMessageLabel.Text = $"Order {order.OrderNumber} has been saved to Order History.";
		PaidTotalLabel.Text = Money(order.TotalAmount);
		PaidMethodLabel.Text = order.PaymentMethod;
		PaidQrLogo.IsVisible = order.PaymentMethod == "QRPh";
		PaidOrderLabel.Text = order.OrderNumber;
		PaidTypeLabel.Text = $"{order.OrderType} • {order.ItemCount} " + (order.ItemCount == 1 ? "item" : "items");
		if (DateTime.TryParse(order.CreatedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime paidAt))
			PaidDateLabel.Text = paidAt.ToString("MMM d, yyyy • h:mm tt", CultureInfo.InvariantCulture);
		else
			PaidDateLabel.Text = order.CreatedAt;

		SuccessScreen.Opacity = 1;
		SuccessScreen.IsVisible = true;
		QrPopup.IsVisible = false;
		Backdrop.IsVisible = false;
	}

	private async void OnViewReceiptClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("receipt", false);
	}

	private async void OnNewOrderClicked(object sender, EventArgs e)
	{
		App.Order.ResetForNewOrder();
		await Shell.Current.GoToAsync("//home", false);
	}

}

