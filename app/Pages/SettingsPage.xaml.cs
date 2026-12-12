using System.Globalization;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class SettingsPage : ContentPage
{
	// The single settings row, loaded every time the page is shown
	PosSettings? settings;

	// Distance the toggle knob travels: track 42 - padding 3 x 2 - knob 18
	const double KnobTravel = 18;

	// Dots of the store QR (same drawing as the receipt QR, 21 x 21 modules, '#' = dot).
	// The three finder squares are drawn in the XAML.
	string[] qrDots =
	{
		"........#.##.........",
		".........#.#.........",
		"........####.........",
		"........##.#.........",
		"........#..##........",
		".........####........",
		"........#.#.#........",
		"........#............",
		"#..#..####..###.###..",
		"##.#...#...#...#..##.",
		"......#...#..#.#.....",
		"####...##..##.#...###",
		"#..####..#.#.##.##...",
		"..........#...##..#..",
		".........#..###...###",
		"........#...###.##.##",
		"........#.##....#..##",
		"........#..##...#.###",
		"........#..#..#.#..#.",
		"........######....#.#",
		"........#####.#......",
	};

	public SettingsPage()
	{
		InitializeComponent();
		BuildQr();
	}

	private Color Token(string key)
	{
		return (Color)Application.Current!.Resources[key];
	}

	// "₱1,135" like the design (no decimals)
	private string Money(decimal amount)
	{
		string symbol = settings != null ? settings.CurrencySymbol : "₱";
		return symbol + amount.ToString("N0", CultureInfo.InvariantCulture);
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
			settings = await App.Db.GetSettings();
			if (settings == null)
				throw new Exception(App.Db.StatusMessage);

			// Store card
			StoreNameLabel.Text = settings.StoreName;
			StoreChineseLabel.Text = settings.StoreChineseName;
			string role = App.Order.CurrentEmployee != null ? App.Order.CurrentEmployee.Role : "Cashier";
			ModeLabel.Text = $"{role} Mode";
			// "POS-01" -> "#01"
			string terminal = settings.TerminalCode;
			int dash = terminal.LastIndexOf('-');
			TerminalLabel.Text = "Terminal #" + (dash >= 0 ? terminal.Substring(dash + 1) : terminal);
			ShiftLabel.Text = "Shift started " + App.Order.ShiftStartedAt.ToString("h:mm tt", CultureInfo.InvariantCulture);

			// POS Preferences
			ShowOrderType();
			await SetToggle(SoundTrack, SoundKnob, settings.EnableOrderSound, false);
			await SetToggle(ReceiptTrack, ReceiptKnob, settings.AutoOpenReceipt, false);

			// Register & Data
			VatModeLabel.Text = settings.IsVatInclusive ? "VAT-inclusive (read-only)" : "VAT-exclusive (read-only)";
			CurrencyLabel.Text = $"PHP {settings.CurrencySymbol} • {settings.VatRate * 100:0}% VAT";

			SalesSummary cash = await App.Db.GetTodaySales("Cash");
			SalesSummary qrph = await App.Db.GetTodaySales("QRPh");
			ShiftTotalsLabel.Text = $"Cash {Money(cash.TotalSales)} • QRPh {Money(qrph.TotalSales)}";

			QrCaptionLabel.Text = $"{settings.StoreName} {settings.StoreChineseName} • {settings.TerminalCode}";
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnNavigatedTo] {ex}");
			await DisplayAlertAsync("Error", "Could not load settings.", "OK");
		}
	}

	// ---------- Default Order Type (Dine-In / Takeout) ----------

	private async void OnDineInClicked(object sender, EventArgs e)
	{
		await SaveOrderType("Dine-In");
	}

	private async void OnTakeoutClicked(object sender, EventArgs e)
	{
		await SaveOrderType("Takeout");
	}

	private async Task SaveOrderType(string orderType)
	{
		if (settings == null || settings.DefaultOrderType == orderType)
			return;
		try
		{
			settings.DefaultOrderType = orderType;
			ShowOrderType();
			await App.Db.SaveSettings(settings);
			await App.Order.Refresh();
			// No order being rung up yet: the next one starts with the new default
			if (App.Order.Cart.Count == 0)
				App.Order.ResetForNewOrder();
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.SaveOrderType] {ex}");
			await DisplayAlertAsync("Error", "Could not save the order type.", "OK");
		}
	}

	private void ShowOrderType()
	{
		bool dineIn = settings == null || settings.DefaultOrderType != "Takeout";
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

	// ---------- Toggles (Order Sound, Auto-Open E-Receipt) ----------

	private async void OnSoundClicked(object sender, EventArgs e)
	{
		if (settings == null)
			return;
		try
		{
			settings.EnableOrderSound = !settings.EnableOrderSound;
			await SetToggle(SoundTrack, SoundKnob, settings.EnableOrderSound, true);
			await App.Db.SaveSettings(settings);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnSoundClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not save the sound setting.", "OK");
		}
	}

	private async void OnAutoReceiptClicked(object sender, EventArgs e)
	{
		if (settings == null)
			return;
		try
		{
			settings.AutoOpenReceipt = !settings.AutoOpenReceipt;
			await SetToggle(ReceiptTrack, ReceiptKnob, settings.AutoOpenReceipt, true);
			await App.Db.SaveSettings(settings);
			await App.Order.Refresh();   // the Confirm page reads App.Order.AutoOpenReceipt
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnAutoReceiptClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not save the receipt setting.", "OK");
		}
	}

	// On = coral track, knob right. Off = strong-border track, knob left.
	private async Task SetToggle(Border track, BoxView knob, bool on, bool animate)
	{
		track.BackgroundColor = on ? Token("Coral") : Token("BorderStrong");
		double x = on ? KnobTravel : 0;
		if (animate)
			await knob.TranslateTo(x, 0, Motion.ChipSelect, Motion.InOut);
		else
			knob.TranslationX = x;
	}

	// ---------- Store QRPh Code overlay (not in Figma) ----------

	private void BuildQr()
	{
		for (int i = 0; i < 21; i++)
		{
			QrGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Star });
			QrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
		}

		for (int row = 0; row < 21; row++)
		{
			for (int col = 0; col < 21; col++)
			{
				if (qrDots[row][col] != '#')
					continue;

				var dot = new BoxView
				{
					Color = Token("InkPrimary"),
					WidthRequest = 4.9,
					HeightRequest = 4.9,
					CornerRadius = 1.5,
					HorizontalOptions = LayoutOptions.Center,
					VerticalOptions = LayoutOptions.Center,
				};
				QrGrid.Add(dot, col, row);
			}
		}
	}

	private async void OnViewQrClicked(object sender, EventArgs e)
	{
		QrLayer.Opacity = 0;
		QrLayer.IsVisible = true;
		await QrLayer.FadeTo(1, Motion.Dissolve, Motion.InOut);
	}

	private async void OnCloseQrClicked(object sender, EventArgs e)
	{
		await QrLayer.FadeTo(0, Motion.Dissolve, Motion.InOut);
		QrLayer.IsVisible = false;
	}

	// ---------- Export Shift Summary ----------

	private async void OnExportClicked(object sender, EventArgs e)
	{
		try
		{
			SalesSummary all = await App.Db.GetTodaySales("All");
			SalesSummary cash = await App.Db.GetTodaySales("Cash");
			SalesSummary qrph = await App.Db.GetTodaySales("QRPh");
			string cashier = App.Order.CurrentEmployee != null
				? $"{InputGuard.SanitizeText(App.Order.CurrentEmployee.FullName, InputGuard.MaxPersonNameLength)} ({InputGuard.SanitizeText(App.Order.CurrentEmployee.EmployeeCode, InputGuard.MaxEmployeeIdLength)})"
				: "-";
			string cleanTerminal = InputGuard.SanitizeText(TerminalLabel.Text.Replace("Terminal ", ""), 20, stripFormulaPrefix: false);

			string summary =
				$"Terminal: {cleanTerminal}\n" +
				$"Cashier: {cashier}\n" +
				$"Shift started: {App.Order.ShiftStartedAt.ToString("MMM d, yyyy h:mm tt", CultureInfo.InvariantCulture)}\n" +
				$"Orders today: {all.OrderCount}\n" +
				$"Cash: {Money(cash.TotalSales)} ({cash.OrderCount})\n" +
				$"QRPh: {Money(qrph.TotalSales)} ({qrph.OrderCount})\n" +
				$"Total: {Money(all.TotalSales)}";

			await DisplayAlertAsync("Shift Summary", summary, "OK");
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnExportClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not build the shift summary.", "OK");
		}
	}

	// ---------- Bottom navbar ----------

	private async void OnTabClicked(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		await Shell.Current.GoToAsync((string)button.CommandParameter, false);
	}
}
