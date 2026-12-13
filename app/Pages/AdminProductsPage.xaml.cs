using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class AdminProductsPage : ContentPage
{

	int currentCategoryId = 0;

	const double CardStep = 146;

	const double KnobTravel = 18;

	public AdminProductsPage()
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

		await ShowProducts();
	}

	private async Task ShowProducts()
	{
		List<MenuItems> products = await App.Db.GetAdminProducts();
		List<Categories> categories = await App.Db.GetCategories();
		Dictionary<int, int> groupCounts = await App.Db.GetGroupCounts();

		int available = products.Count(p => p.IsAvailable);
		totalLabel.Text = products.Count.ToString();
		availableLabel.Text = available.ToString();
		soldOutLabel.Text = (products.Count - available).ToString();

		List<CategoryChip> chips = new List<CategoryChip>();
		chips.Add(MakeChip(0, $"All ({products.Count})"));
		foreach (Categories category in categories)
		{
			int count = products.Count(p => p.CategoryId == category.Id);
			chips.Add(MakeChip(category.Id, $"{category.Name} ({count})"));
		}
		chipList.ItemsSource = chips;

		string search = (searchEntry.Text ?? "").Trim();
		List<ProductCard> cards = new List<ProductCard>();
		foreach (MenuItems product in products)
		{
			Categories? category = categories.FirstOrDefault(c => c.Id == product.CategoryId);
			string categoryName = category != null ? category.Name : "";

			if (currentCategoryId != 0 && product.CategoryId != currentCategoryId)
				continue;
			if (search != "" && !product.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
				&& !categoryName.Contains(search, StringComparison.OrdinalIgnoreCase))
				continue;

			cards.Add(MakeCard(product, categoryName, groupCounts.GetValueOrDefault(product.Id)));
		}

		productList.ItemsSource = cards;

		productList.HeightRequest = cards.Count * CardStep;
		dishCountLabel.Text = cards.Count == 1 ? "1 dish" : $"{cards.Count} dishes";
		emptyLabel.Text = search != "" ? "No dishes match your search" : "No dishes in this category";
		emptyLabel.IsVisible = cards.Count == 0;
	}

	private CategoryChip MakeChip(int categoryId, string text)
	{
		bool active = categoryId == currentCategoryId;
		CategoryChip chip = new CategoryChip();
		chip.CategoryId = categoryId;
		chip.Text = text;
		chip.Height = active ? 29 : 31;
		chip.StrokeWidth = active ? 0 : 1;
		chip.Stroke = new SolidColorBrush(Res(active ? "Coral" : "BorderDefault"));
		chip.Background = Res(active ? "Coral" : "BgSurface");
		chip.TextColor = Res(active ? "OnBrand" : "InkSecondary");
		chip.Font = active ? "PoppinsSemiBold" : "PoppinsMedium";
		return chip;
	}

	private ProductCard MakeCard(MenuItems product, string categoryName, int groups)
	{
		bool on = product.IsAvailable;
		ProductCard card = new ProductCard();
		card.Id = product.Id;
		card.IsAvailable = on;
		card.Name = product.Name;
		card.Image = product.ImageKey;
		card.ImageOpacity = on ? 1 : 0.4;
		card.NameColor = Res(on ? "InkPrimary" : "InkMuted");
		card.Meta = categoryName + "  •  " + (groups == 1 ? "1 option group" : $"{groups} option groups");
		card.PriceText = $"₱{product.BasePrice:N2}";
		card.TrackColor = Res(on ? "Success" : "BorderStrong");
		card.KnobX = on ? KnobTravel : 0;
		card.BadgeText = on ? "Available" : "Sold Out";
		card.BadgeColor = Res(on ? "Success" : "Danger");
		card.BadgeBackground = Res(on ? "SuccessSoft" : "DangerSoft");
		return card;
	}

	private async void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		await ShowProducts();
	}

	private async void OnChipClicked(object sender, EventArgs e)
	{
		CategoryChip chip = (CategoryChip)((Button)sender).CommandParameter;
		currentCategoryId = chip.CategoryId;
		await ShowProducts();
	}

	private async void OnToggleClicked(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		ProductCard card = (ProductCard)button.CommandParameter;
		bool on = !card.IsAvailable;
		try
		{

			Border track = (Border)((Grid)button.Parent).Children[0];
			BoxView knob = (BoxView)track.Content;
			track.BackgroundColor = Res(on ? "Success" : "BorderStrong");
			await knob.TranslateToAsync(on ? KnobTravel : 0, 0, Motion.ChipSelect, Motion.InOut);

			await App.Db.SetProductAvailable(card.Id, on);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[AdminProductsPage.OnToggleClicked] {ex}");
			await DisplayAlertAsync("Products", "Could not update product availability.", "OK");
		}
		await ShowProducts();
	}

	private async void OnEditClicked(object sender, EventArgs e)
	{
		ProductCard card = (ProductCard)((Button)sender).CommandParameter;
		ProductEditorPage.ProductId = card.Id;
		await Shell.Current.GoToAsync("product-editor", false);
	}

	private async void OnAddItemClicked(object sender, EventArgs e)
	{
		ProductEditorPage.ProductId = 0;
		await Shell.Current.GoToAsync("product-editor", false);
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
			System.Diagnostics.Debug.WriteLine($"[AdminProductsPage.OnConfirmSignOutClicked] {ex}");
			await DisplayAlertAsync("Sign Out", "Could not complete sign-out.", "OK");
		}
	}

#if DEBUG

	public async Task DebugShow(string state)
	{
		List<Categories> categories = await App.Db.GetCategories();
		Categories? category = categories.FirstOrDefault(c => c.Name == state || c.Code == state.ToLower());
		if (category != null)
		{
			currentCategoryId = category.Id;
			await ShowProducts();
		}

		if (state == "signout")
			await ShowSignOut(false);

		searchEntry.Unfocus();
		signOutCancelButton.Unfocus();
	}
#endif
}

public class CategoryChip
{
	public int CategoryId { get; set; }
	public string Text { get; set; } = "";
	public double Height { get; set; }
	public double StrokeWidth { get; set; }
	public Brush Stroke { get; set; } = Brush.Transparent;
	public Color Background { get; set; } = Colors.Transparent;
	public Color TextColor { get; set; } = Colors.Transparent;
	public string Font { get; set; } = "";
}

public class ProductCard
{
	public int Id { get; set; }
	public bool IsAvailable { get; set; }
	public string Name { get; set; } = "";
	public string Image { get; set; } = "";
	public double ImageOpacity { get; set; }
	public Color NameColor { get; set; } = Colors.Transparent;
	public string Meta { get; set; } = "";
	public string PriceText { get; set; } = "";
	public Color TrackColor { get; set; } = Colors.Transparent;
	public double KnobX { get; set; }
	public string BadgeText { get; set; } = "";
	public Color BadgeColor { get; set; } = Colors.Transparent;
	public Color BadgeBackground { get; set; } = Colors.Transparent;
}
