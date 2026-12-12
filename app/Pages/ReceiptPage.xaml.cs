using System.Globalization;
using Funka.Services;

namespace Funka.Pages;

public partial class ReceiptPage : ContentPage
{
	// Dots of the receipt QR from the design (21 x 21 modules, '#' = dot).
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

	public ReceiptPage()
	{
		InitializeComponent();
		BuildQr();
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
					Color = (Color)Application.Current!.Resources["InkPrimary"],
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

	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		if (!InputGuard.IsAuthenticated)
		{
			await Shell.Current.GoToAsync("//login", false);
			return;
		}
		try
		{
			// Load the paid order back from SQLite.
			var order = await App.Db.GetOrder(App.Order.ReceiptOrderId);
			if (order == null)
			{
				await DisplayAlertAsync("Receipt", "Order receipt could not be found.", "OK");
				return;
			}
			var lines = await App.Db.GetOrderItems(order.Id);

			DateTime paidAt = InputGuard.ParseIsoOrFallback(order.CreatedAt);
			OrderIdLabel.Text = order.OrderNumber;
			DateTimeLabel.Text = paidAt.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) + " • "
				+ paidAt.ToString("h:mm tt", CultureInfo.InvariantCulture);
			OrderTypeLabel.Text = order.OrderType;

			PaymentLabel.Text = order.PaymentMethod;
			QrphLogo.IsVisible = order.PaymentMethod == "QRPh";
			CashIcon.IsVisible = order.PaymentMethod == "Cash";

			// "Solo • Mild" -> " (Solo, Mild)" like the design.
			foreach (var line in lines)
			{
				if (line.OptionsSummarySnapshot != "")
					line.OptionsSummarySnapshot = " (" + line.OptionsSummarySnapshot.Replace(" • ", ", ") + ")";
			}
			LinesView.ItemsSource = lines;
			// Each row is 18 tall + 5 above and below (28). The list Margin of -5 removes the outer 5s.
			LinesView.HeightRequest = lines.Count * 28;

			VatLabel.Text = $"₱{order.VatAmount:N2}";
			TotalLabel.Text = $"₱{order.TotalAmount:N2}";
			ReceiptCodeLabel.Text = order.ReceiptCode;

			// Figma "E-Receipt - Order History": only Share Receipt (full width), and the QR card
			// fills the space down to it (282 with two order lines; each extra line takes 28 of it).
			bool fromHistory = App.Order.ReceiptFromHistory;
			NewOrderButton.IsVisible = !fromHistory;
			Grid.SetColumnSpan(ShareButton, fromHistory ? 2 : 1);
			QrCard.HeightRequest = fromHistory ? Math.Max(214, 282 - (lines.Count - 2) * 28) : -1;
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[ReceiptPage.OnNavigatedTo] {ex}");
			await DisplayAlertAsync("Receipt", "Could not load the receipt.", "OK");
		}
	}

	private async void OnBackClicked(object sender, EventArgs e)
	{
		// From Order History: back to the list, the order in progress is kept
		if (App.Order.ReceiptFromHistory)
		{
			await Shell.Current.GoToAsync("..", false);
			return;
		}
		await StartNewOrder();
	}

	private async void OnNewOrderClicked(object sender, EventArgs e)
	{
		await StartNewOrder();
	}

	private async void OnShareClicked(object sender, EventArgs e)
	{
		await DisplayAlertAsync("Share Receipt", "Sharing is not available yet.", "OK");
	}

	// Resets the order choices for the next customer and goes back to Home
	// (the cart was already emptied at checkout).
	private async Task StartNewOrder()
	{
		App.Order.ResetForNewOrder();
		await Shell.Current.GoToAsync("//home", false);
	}
}
