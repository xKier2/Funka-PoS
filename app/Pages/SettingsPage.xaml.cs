using System.Globalization;
using System.Text.RegularExpressions;
using Funka.Data;

namespace Funka.Pages;

public partial class SettingsPage : ContentPage
{

	PosSettings? settings;

	const double KnobTravel = 18;

	int availabilityCategoryId = 0;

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

	private string Money(decimal amount)
	{
		string symbol = settings != null ? settings.CurrencySymbol : "₱";
		return symbol + amount.ToString("N0", CultureInfo.InvariantCulture);
	}

	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		try
		{
			settings = await App.Db.GetSettings();
			if (settings == null)
				throw new Exception(App.Db.StatusMessage);

			StoreNameLabel.Text = settings.StoreName;
			StoreChineseLabel.Text = settings.StoreChineseName;
			ModeLabel.Text = "Cashier Mode";

			string terminal = settings.TerminalCode;
			int dash = terminal.LastIndexOf('-');
			TerminalLabel.Text = "Terminal #" + (dash >= 0 ? terminal.Substring(dash + 1) : terminal);
			ShiftLabel.Text = "Shift started " + App.Order.ShiftStartedAt.ToString("h:mm tt", CultureInfo.InvariantCulture);

			ShowOrderType();
			SetToggle(SoundTrack, SoundKnob, settings.EnableOrderSound);
			SetToggle(ReceiptTrack, ReceiptKnob, settings.AutoOpenReceipt);

			VatModeLabel.Text = settings.IsVatInclusive ? "VAT-inclusive (read-only)" : "VAT-exclusive (read-only)";
			CurrencyLabel.Text = $"PHP {settings.CurrencySymbol} • {settings.VatRate * 100:0}% VAT";

			SalesSummary cash = await App.Db.GetTodaySales("Cash");
			SalesSummary qrph = await App.Db.GetTodaySales("QRPh");
			ShiftTotalsLabel.Text = $"Cash {Money(cash.TotalSales)} • QRPh {Money(qrph.TotalSales)}";

			await RefreshAvailabilitySubtitle();

			QrCaptionLabel.Text = $"{settings.StoreName} {settings.StoreChineseName} • {settings.TerminalCode}";
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnNavigatedTo] {ex}");
			await DisplayAlertAsync("Error", "Could not load settings.", "OK");
		}
	}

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

	private async void OnSoundClicked(object sender, EventArgs e)
	{
		if (settings == null)
			return;
		try
		{
			settings.EnableOrderSound = !settings.EnableOrderSound;
			SetToggle(SoundTrack, SoundKnob, settings.EnableOrderSound);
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
			SetToggle(ReceiptTrack, ReceiptKnob, settings.AutoOpenReceipt);
			await App.Db.SaveSettings(settings);
			await App.Order.Refresh();
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnAutoReceiptClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not save the receipt setting.", "OK");
		}
	}

	private void SetToggle(Border track, BoxView knob, bool on)
	{
		track.BackgroundColor = on ? Token("Coral") : Token("BorderStrong");
		knob.TranslationX = on ? KnobTravel : 0;
	}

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

	private void OnViewQrClicked(object sender, EventArgs e)
	{
		QrLayer.Opacity = 1;
		QrLayer.IsVisible = true;
	}

	private void OnCloseQrClicked(object sender, EventArgs e)
	{
		QrLayer.IsVisible = false;
	}

	private async void OnExportClicked(object sender, EventArgs e)
	{
		try
		{
			SalesSummary all = await App.Db.GetTodaySales("All");
			SalesSummary cash = await App.Db.GetTodaySales("Cash");
			SalesSummary qrph = await App.Db.GetTodaySales("QRPh");
			string cashier = App.Order.CurrentEmployee != null
				? $"{App.Order.CurrentEmployee.FullName} ({App.Order.CurrentEmployee.EmployeeCode})"
				: "-";
			string cleanTerminal = TerminalLabel.Text.Replace("Terminal ", "");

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

	private async Task RefreshAvailabilitySubtitle()
	{
		List<MenuItems> products = await App.Db.GetAllProducts();
		int soldOut = products.Count(p => !p.IsAvailable);
		MenuAvailabilitySubtitle.Text = soldOut == 0
			? $"All {products.Count} dishes available"
			: $"{products.Count - soldOut} available • {soldOut} sold out";
	}

	private async void OnManageAvailabilityClicked(object sender, EventArgs e)
	{
		availabilityCategoryId = 0;
		await LoadAvailabilityList();
		AvailabilityLayer.Opacity = 1;
		AvailabilityLayer.IsVisible = true;
	}

	private void OnCloseAvailabilityClicked(object sender, EventArgs e)
	{
		AvailabilityLayer.IsVisible = false;
	}

	private async Task LoadAvailabilityList()
	{
		try
		{
			List<MenuItems> products = await App.Db.GetAllProducts();
			List<Categories> categories = await App.Db.GetCategories();

			int available = products.Count(p => p.IsAvailable);
			int soldOut = products.Count - available;
			AvailabilitySummaryLabel.Text = $"{available} available • {soldOut} sold out";
			MenuAvailabilitySubtitle.Text = soldOut == 0
				? $"All {products.Count} dishes available"
				: $"{available} available • {soldOut} sold out";

			List<AvailabilityChip> chips = new List<AvailabilityChip>();
			chips.Add(MakeAvailabilityChip(0, $"All ({products.Count})"));
			foreach (Categories cat in categories)
			{
				int count = products.Count(p => p.CategoryId == cat.Id);
				chips.Add(MakeAvailabilityChip(cat.Id, $"{cat.Name} ({count})"));
			}
			AvailabilityChipList.ItemsSource = chips;

			List<AvailabilityRow> rows = new List<AvailabilityRow>();
			foreach (MenuItems p in products)
			{
				if (availabilityCategoryId != 0 && p.CategoryId != availabilityCategoryId)
					continue;

				Categories? cat = categories.FirstOrDefault(c => c.Id == p.CategoryId);
				bool on = p.IsAvailable;
				rows.Add(new AvailabilityRow
				{
					Id = p.Id,
					IsAvailable = on,
					Name = p.Name,
					CategoryName = cat != null ? cat.Name : "",
					Image = p.ImageKey,
					ImageOpacity = on ? 1 : 0.45,
					NameColor = Token(on ? "InkPrimary" : "InkMuted"),
					TrackColor = Token(on ? "Success" : "BorderStrong"),
					KnobX = on ? KnobTravel : 0,
					BadgeText = on ? "Available" : "Sold Out",
					BadgeColor = Token(on ? "Success" : "Danger"),
					BadgeBackground = Token(on ? "SuccessSoft" : "DangerSoft")
				});
			}
			AvailabilityProductList.ItemsSource = rows;
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.LoadAvailabilityList] {ex}");
			await DisplayAlertAsync("Error", "Could not load menu items.", "OK");
		}
	}

	private AvailabilityChip MakeAvailabilityChip(int categoryId, string text)
	{
		bool active = categoryId == availabilityCategoryId;
		return new AvailabilityChip
		{
			CategoryId = categoryId,
			Text = text,
			StrokeWidth = active ? 0 : 1,
			Stroke = new SolidColorBrush(Token(active ? "Coral" : "BorderDefault")),
			Background = Token(active ? "Coral" : "BgCanvas"),
			TextColor = Token(active ? "OnBrand" : "InkSecondary"),
			Font = active ? "PoppinsSemiBold" : "PoppinsMedium"
		};
	}

	private async void OnAvailabilityChipClicked(object sender, EventArgs e)
	{
		AvailabilityChip chip = (AvailabilityChip)((Button)sender).CommandParameter;
		availabilityCategoryId = chip.CategoryId;
		await LoadAvailabilityList();
	}

	private async void OnProductAvailabilityToggled(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		AvailabilityRow row = (AvailabilityRow)button.CommandParameter;
		bool on = !row.IsAvailable;
		try
		{
			Border track = (Border)((Grid)button.Parent).Children[0];
			BoxView knob = (BoxView)track.Content;
			track.BackgroundColor = Token(on ? "Success" : "BorderStrong");
			knob.TranslationX = on ? KnobTravel : 0;

			await App.Db.SetProductAvailable(row.Id, on);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnProductAvailabilityToggled] {ex}");
			await DisplayAlertAsync("Error", "Could not update availability.", "OK");
		}
		await LoadAvailabilityList();
	}

	private void OnOpenAddStaffClicked(object sender, EventArgs e)
	{
		StaffIdEntry.Text = "";
		StaffNameEntry.Text = "";
		StaffPasswordEntry.Text = "";
		AddStaffLayer.Opacity = 1;
		AddStaffLayer.IsVisible = true;
	}

	private void OnCloseAddStaffClicked(object sender, EventArgs e)
	{
		StaffIdEntry.Unfocus();
		StaffNameEntry.Unfocus();
		StaffPasswordEntry.Unfocus();
		AddStaffLayer.IsVisible = false;
	}

	private void OnStaffIdTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.NewTextValue))
			return;
		string digitsOnly = Regex.Replace(e.NewTextValue, @"[^0-9]", "");
		if (digitsOnly != e.NewTextValue)
		{
			StaffIdEntry.Text = digitsOnly;
			StaffIdEntry.CursorPosition = digitsOnly.Length;
		}
	}

	private void OnStaffPasswordTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.NewTextValue))
			return;
		string digitsOnly = Regex.Replace(e.NewTextValue, @"[^0-9]", "");
		if (digitsOnly != e.NewTextValue)
		{
			StaffPasswordEntry.Text = digitsOnly;
			StaffPasswordEntry.CursorPosition = digitsOnly.Length;
		}
	}

	private void OnStaffIdCompleted(object sender, EventArgs e)
	{
		StaffNameEntry.Focus();
	}

	private void OnStaffNameCompleted(object sender, EventArgs e)
	{
		StaffPasswordEntry.Focus();
	}

	private void OnStaffPasswordCompleted(object sender, EventArgs e)
	{
		OnSaveStaffClicked(sender, e);
	}

	private async void OnSaveStaffClicked(object sender, EventArgs e)
	{
		if (!SaveStaffButton.IsEnabled)
			return;

		SaveStaffButton.IsEnabled = false;
		try
		{
			string code = (StaffIdEntry.Text ?? "").Trim();
			string name = (StaffNameEntry.Text ?? "").Trim();
			string password = StaffPasswordEntry.Text ?? "";

			string error = await App.Db.AddStaff(code, name, password);
			if (error != "")
			{
				await DisplayAlertAsync("Add Staff Account", error, "OK");
				StaffPasswordEntry.Text = "";
				return;
			}

			OnCloseAddStaffClicked(sender, e);
			await DisplayAlertAsync("Account Created", $"Staff account for {name} (ID: {code}) is ready.", "OK");
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[SettingsPage.OnSaveStaffClicked] {ex}");
			await DisplayAlertAsync("Add Staff Account", "Could not create the account.", "OK");
			StaffPasswordEntry.Text = "";
		}
		finally
		{
			SaveStaffButton.IsEnabled = true;
		}
	}

	private async void OnTabClicked(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		await Shell.Current.GoToAsync((string)button.CommandParameter, false);
	}
}

public class AvailabilityChip
{
	public int CategoryId { get; set; }
	public string Text { get; set; } = "";
	public double StrokeWidth { get; set; }
	public Brush Stroke { get; set; } = Brush.Transparent;
	public Color Background { get; set; } = Colors.Transparent;
	public Color TextColor { get; set; } = Colors.Transparent;
	public string Font { get; set; } = "";
}

public class AvailabilityRow
{
	public int Id { get; set; }
	public bool IsAvailable { get; set; }
	public string Name { get; set; } = "";
	public string CategoryName { get; set; } = "";
	public string Image { get; set; } = "";
	public double ImageOpacity { get; set; }
	public Color NameColor { get; set; } = Colors.Transparent;
	public Color TrackColor { get; set; } = Colors.Transparent;
	public double KnobX { get; set; }
	public string BadgeText { get; set; } = "";
	public Color BadgeColor { get; set; } = Colors.Transparent;
	public Color BadgeBackground { get; set; } = Colors.Transparent;
}

