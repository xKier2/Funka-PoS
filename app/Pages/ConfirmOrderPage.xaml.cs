using System.Globalization;
using System.Security.Cryptography;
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
		if (!InputGuard.IsAuthenticated)
		{
			await Shell.Current.GoToAsync("//login", false);
			return;
		}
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
		decimal total = Math.Clamp(App.Order.Total, 0m, InputGuard.MaxCashTendered);

		roundAmount = Math.Min(InputGuard.MaxCashTendered, Math.Ceiling(total / 100m) * 100m);
		if (roundAmount == total && roundAmount + 100m <= InputGuard.MaxCashTendered)
			roundAmount += 100m;
		bigAmount = Math.Min(InputGuard.MaxCashTendered, Math.Ceiling(roundAmount / 500m) * 500m);
		if (bigAmount == roundAmount && bigAmount + 500m <= InputGuard.MaxCashTendered)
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
		if (!InputGuard.TryParseMoney(CashEntry.Text, 0m, InputGuard.MaxCashTendered, out cashReceived))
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

			await OpenQrPopup();
		}
		else
		{
			if (!InputGuard.TryParseMoney(CashEntry.Text, 0.01m, InputGuard.MaxCashTendered, out decimal validCash))
			{
				await DisplayAlertAsync("Cash Payment", $"Enter a valid cash amount up to ₱{InputGuard.MaxCashTendered:N2}.", "OK");
				return;
			}
			cashReceived = validCash;
			if (cashReceived < App.Order.Total)
			{
				await DisplayAlertAsync("Cash Payment", "Cash received is less than the total amount.", "OK");
				return;
			}

			await PayAndShowSuccess("");
		}
	}

	private async Task OpenQrPopup()
	{
		QrAmountLabel.Text = Money(App.Order.Total);
		QrMerchantLabel.Text = $"Order {App.Order.OrderId} • Funka";
		RefEntry.Text = "";
		await ShowPopup(QrPopup);
	}

	private async Task ShowPopup(View popup)
	{
		Backdrop.Opacity = 0;
		popup.Opacity = 0;
		Backdrop.IsVisible = true;
		popup.IsVisible = true;

		await Task.WhenAll(Backdrop.FadeTo(1, Motion.Dissolve, Motion.InOut),
		                   popup.FadeTo(1, Motion.Dissolve, Motion.InOut));
	}

	private void OnCloseQrClicked(object sender, EventArgs e)
	{
		QrPopup.IsVisible = false;
		Backdrop.IsVisible = false;
	}

	private async void OnConfirmQrClicked(object sender, EventArgs e)
	{
		string? validRef = InputGuard.ValidateReference(RefEntry.Text);
		if (validRef == null)
		{
			await DisplayAlertAsync("QRPh Reference",
				"Reference number may only contain letters, numbers, and hyphens (up to 24 characters).", "OK");
			return;
		}
		await PayAndShowSuccess(validRef);
	}

	private async Task PayAndShowSuccess(string reference)
	{

		if (reference == "")
			reference = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);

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
		DateTime paidAt = InputGuard.ParseIsoOrFallback(order.CreatedAt);
		PaidDateLabel.Text = paidAt.ToString("MMM d, yyyy • h:mm tt", CultureInfo.InvariantCulture);

		SuccessScreen.Opacity = 0;
		SuccessScreen.IsVisible = true;
		await SuccessScreen.FadeTo(1, Motion.Dissolve, Motion.InOut);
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

#if DEBUG

	public async Task DebugShow(string state)
	{
		if (state == "cash")
		{
			App.Order.Payment = PaymentMethod.Cash;
			RefreshPayment();
		}
		else
		{
			App.Order.Payment = PaymentMethod.QRPh;
			RefreshPayment();
		}

		if (state == "qr")
			await OpenQrPopup();
		else if (state == "success")
			await PayAndShowSuccess("");
	}
#endif
}
