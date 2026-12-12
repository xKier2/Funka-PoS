using Funka.Models;
using Funka.Services;

namespace Funka.Pages;

public partial class HomePage : ContentPage
{
	// Home filter state
	Category currentCategory = Category.All;

	// Dish sheet state
	Dish? currentDish;
	int[] selected = new int[0];   // chosen choice index per option group
	int quantity = 1;
	const int MinQuantity = 1;
	const int MaxQuantity = 5;

	// Controls of the option rows, one entry per option group (built in ShowDish)
	List<VerticalStackLayout> drawers = new List<VerticalStackLayout>();
	List<Label> summaryLabels = new List<Label>();
	List<Image> chevrons = new List<Image>();
	List<List<Button>> chipButtons = new List<List<Button>>();

	public HomePage()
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
		// Load the cart, next order number and menu from SQLite
		// (the cart may have changed on the Confirm page)
		await App.Order.Refresh();
		await ShowProducts();
		RefreshActiveOrderBar();
	}

	// ===================== Home: categories, search, grid =====================

	private async Task ShowProducts()
	{
		string search = searchEntry.Text ?? "";
		string categoryCode = currentCategory == Category.All ? "" : currentCategory.ToString().ToLower();
		List<Dish> dishes = await App.Db.GetMenu(categoryCode, search);

		productList.ItemsSource = dishes;
		productCountLabel.Text = $"{dishes.Count} products available";
	}

	private async void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		await ShowProducts();
	}

	private async void OnCategoryClicked(object sender, EventArgs e)
	{
		string name = (string)((Button)sender).CommandParameter;
		await SelectCategory(Enum.Parse<Category>(name));
	}

	private async Task SelectCategory(Category category)
	{
		currentCategory = category;

		SetCategoryLook(catAllBubble, catAllLabel, currentCategory == Category.All);
		SetCategoryLook(catMainsBubble, catMainsLabel, currentCategory == Category.Mains);
		SetCategoryLook(catDumplingsBubble, catDumplingsLabel, currentCategory == Category.Dumplings);
		SetCategoryLook(catDessertsBubble, catDessertsLabel, currentCategory == Category.Desserts);
		SetCategoryLook(catBeveragesBubble, catBeveragesLabel, currentCategory == Category.Beverages);

		await ShowProducts();
	}

	private void SetCategoryLook(Border bubble, Label label, bool active)
	{
		if (active)
		{
			bubble.BackgroundColor = Res("CoralSoft");
			bubble.Stroke = Res("Coral");
			bubble.StrokeThickness = 1.5;
			bubble.Shadow = null!; // selected bubble has no shadow
			label.FontFamily = "PoppinsSemiBold";
			label.TextColor = Res("Coral");
		}
		else
		{
			bubble.BackgroundColor = Res("BgSurface");
			bubble.Stroke = Res("BorderHairline");
			bubble.StrokeThickness = 1;
			bubble.Shadow = (Shadow)Application.Current!.Resources["Elevation"];
			label.FontFamily = "PoppinsRegular";
			label.TextColor = Res("InkSecondary");
		}
	}

	private void RefreshActiveOrderBar()
	{
		int count = App.Order.ItemCount;
		activeOrderBar.IsVisible = count > 0;

		// Leave room so the last cards can scroll above the floating bar (bar 60 + gap 16).
		// The list keeps its -6 sides (see the spacing note in the XAML).
		productList.Margin = count > 0 ? new Thickness(-6, 0, -6, 76) : new Thickness(-6, 0, -6, 0);
		// Figma "Home - Active Order" uses 12 bottom padding instead of 14
		mainContent.Padding = count > 0 ? new Thickness(20, 22, 20, 12) : new Thickness(20, 22, 20, 14);

		orderCountLabel.Text = count == 1 ? "1 item added" : $"{count} items added";
		decimal total = App.Order.Total;
		orderTotalWholeLabel.Text = Math.Floor(total).ToString("0");
		orderTotalDecLabel.Text = (total - Math.Floor(total)).ToString(".00");
	}

	// Bottom navbar: Order History / Settings tabs
	private async void OnTabClicked(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		await Shell.Current.GoToAsync((string)button.CommandParameter, false);
	}

	private async void OnActiveOrderClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("confirm", false);
	}

	// ===================== Dish sheet =====================

	private async void OnDishClicked(object sender, EventArgs e)
	{
		Dish dish = (Dish)((Button)sender).CommandParameter;
		ShowDish(dish);

		// Slide the sheet up from below while the backdrop fades in
		dishSheet.TranslationY = 740;
		sheetBackdrop.Opacity = 0;
		sheetLayer.IsVisible = true;
		await Task.WhenAll(
			dishSheet.TranslateTo(0, 0, Motion.SheetIn, Motion.SheetInEasing),
			sheetBackdrop.FadeTo(1, Motion.SheetIn));
	}

	private async void OnCloseSheetClicked(object sender, EventArgs e)
	{
		await Task.WhenAll(
			dishSheet.TranslateTo(0, 740, Motion.SheetOut, Motion.SheetOutEasing),
			sheetBackdrop.FadeTo(0, Motion.SheetOut));
		sheetLayer.IsVisible = false;
	}

	// Keeps the dark arch and its doodle pattern proportional to the sheet width.
	// Figma (411 wide): a 580 circle (= width x 580/411) whose bottom touches the hero's 264 line,
	// with the pattern covering the visible bottom 298 of it.
	const double HeroHeight = 264;
	const double PatternHeight = 298;

	private void OnDishSheetSizeChanged(object? sender, EventArgs e)
	{
		double width = dishSheet.Width;
		if (width <= 0)
			return;

		double arch = Math.Round(width * 580.0 / 411.0, 1);
		double side = (arch - width) / 2;

		heroArch.HeightRequest = arch;
		heroArch.Margin = new Thickness(-side, HeroHeight - arch, -side, 0);
		heroArch.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = arch / 2 };

		heroPattern.HeightRequest = PatternHeight;
		heroPattern.Margin = new Thickness(0, arch - PatternHeight, 0, 0);
	}

	private void ShowDish(Dish dish)
	{
		currentDish = dish;
		quantity = 1;

		sheetNameLabel.Text = dish.Name;
		sheetSubtitleLabel.Text = dish.HeroSubtitle;
		sheetImage.Source = dish.Image;
		sheetPriceLabel.Text = dish.Price.ToString("0");
		// Figma: the Hot Pot sheet has 8 above the title, the other dishes 6
		sheetTitleStack.Padding = new Thickness(0, dish.Name == "Hot Pot" ? 8 : 6, 0, 0);

		// Allergen tags (amber), or one green tag when there are none
		allergenStrip.Children.Clear();
		if (dish.Allergens.Count == 0)
		{
			allergenStrip.Children.Add(MakeTag("No Major Allergens", "SuccessSoft", "Success"));
		}
		else
		{
			foreach (string allergen in dish.Allergens)
				allergenStrip.Children.Add(MakeTag(allergen, "WarningSoft", "Warning"));
		}

		// Option rows: start with each group's default choice, all rows closed
		selected = new int[dish.Options.Count];
		optionRows.Children.Clear();
		drawers.Clear();
		summaryLabels.Clear();
		chevrons.Clear();
		chipButtons.Clear();

		for (int g = 0; g < dish.Options.Count; g++)
		{
			selected[g] = dish.Options[g].DefaultIndex;
			optionRows.Children.Add(MakeOptionRow(dish.Options[g], g));
			optionRows.Children.Add(new BoxView { HeightRequest = 1, Color = Res("BorderDefault") });
			UpdateRow(g);
		}

		UpdateQuantity();
	}

	private Border MakeTag(string text, string fillKey, string textKey)
	{
		return new Border
		{
			Padding = new Thickness(12, 5),
			StrokeThickness = 0,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 13 },
			BackgroundColor = Res(fillKey),
			Content = new Label
			{
				Text = text,
				HeightRequest = 16, // Medium 12/16
				VerticalTextAlignment = TextAlignment.Center,
				FontFamily = "PoppinsMedium",
				FontSize = 12,
				TextColor = Res(textKey)
			}
		};
	}

	/// <summary>One accordion row: header (icon, title, summary, chevron) + hidden chip drawer.</summary>
	private VerticalStackLayout MakeOptionRow(OptionGroup group, int g)
	{
		// --- Header (58 high, padding 18,2) ---
		Image icon = new Image
		{
			Source = $"ic_{group.Icon.ToLower()}_{(group.IconCoral ? "coral" : "ink2")}.png",
			WidthRequest = 20,
			HeightRequest = 20,
			VerticalOptions = LayoutOptions.Center
		};
		Label title = new Label
		{
			Text = group.Title,
			FontFamily = "PoppinsMedium",
			FontSize = 15,
			HeightRequest = 22, // Medium 15/22
			VerticalTextAlignment = TextAlignment.Center,
			VerticalOptions = LayoutOptions.Center
		};
		HorizontalStackLayout left = new HorizontalStackLayout { Spacing = 12, VerticalOptions = LayoutOptions.Center };
		left.Children.Add(icon);
		left.Children.Add(title);

		Label summary = new Label
		{
			FontSize = 13,
			HeightRequest = 20, // 13/20
			VerticalTextAlignment = TextAlignment.Center,
			VerticalOptions = LayoutOptions.Center
		};
		Image chevron = new Image
		{
			Source = "ic_chevron_muted.png",
			WidthRequest = 16,
			HeightRequest = 16,
			Margin = new Thickness(1),
			VerticalOptions = LayoutOptions.Center
		};
		HorizontalStackLayout right = new HorizontalStackLayout
		{
			Spacing = 8,
			HorizontalOptions = LayoutOptions.End,
			VerticalOptions = LayoutOptions.Center
		};
		right.Children.Add(summary);
		right.Children.Add(chevron);

		Button headerButton = new Button
		{
			BackgroundColor = Colors.Transparent,
			BorderWidth = 0,
			CommandParameter = g
		};
		headerButton.Clicked += OnOptionHeaderClicked;

		Grid header = new Grid { HeightRequest = 58, Padding = new Thickness(2, 0) };
		header.Children.Add(left);
		header.Children.Add(right);
		header.Children.Add(headerButton);

		// --- Drawer: chips wrapped into lines that fit 364 wide ---
		VerticalStackLayout drawer = new VerticalStackLayout
		{
			Spacing = 8,
			Padding = new Thickness(2, 2, 2, 18),
			IsVisible = false
		};
		List<Button> chips = new List<Button>();
		HorizontalStackLayout line = new HorizontalStackLayout { Spacing = 8 };
		double lineWidth = 0;

		for (int c = 0; c < group.Choices.Count; c++)
		{
			Button chip = new Button
			{
				Text = group.Choices[c].Label,
				FontSize = 12,
				HeightRequest = 34,
				Padding = new Thickness(13, 7),
				CornerRadius = 17,
				BorderWidth = 1,
				CommandParameter = new int[] { g, c }
			};
			chip.Clicked += OnChipClicked;
			chips.Add(chip);

			// Rough chip width: ~7 per character + padding; start a new line when full
			double chipWidth = group.Choices[c].Label.Length * 7 + 28;
			if (lineWidth > 0 && lineWidth + 8 + chipWidth > 364)
			{
				drawer.Children.Add(line);
				line = new HorizontalStackLayout { Spacing = 8 };
				lineWidth = 0;
			}
			line.Children.Add(chip);
			lineWidth += (lineWidth > 0 ? 8 : 0) + chipWidth;
		}
		drawer.Children.Add(line);

		drawers.Add(drawer);
		summaryLabels.Add(summary);
		chevrons.Add(chevron);
		chipButtons.Add(chips);

		VerticalStackLayout row = new VerticalStackLayout();
		row.Children.Add(header);
		row.Children.Add(drawer);
		return row;
	}

	/// <summary>Updates the summary text/color and chip colors of one option row.</summary>
	private void UpdateRow(int g)
	{
		OptionGroup group = currentDish!.Options[g];
		int index = selected[g];

		// Summary is coral when the group's accent rule says so
		bool accent = group.Accent == AccentMode.Always
			|| (group.Accent == AccentMode.WhenNotDefaultFirst && index != 0);
		summaryLabels[g].Text = group.Choices[index].RowText;
		summaryLabels[g].FontFamily = accent ? "PoppinsSemiBold" : "PoppinsRegular";
		summaryLabels[g].TextColor = accent ? Res("Coral") : Res("InkSecondary");

		for (int c = 0; c < chipButtons[g].Count; c++)
		{
			Button chip = chipButtons[g][c];
			if (c == index)
			{
				chip.BackgroundColor = Res("Coral");
				chip.BorderColor = Res("Coral");
				chip.TextColor = Res("OnBrand");
				chip.FontFamily = "PoppinsMedium";
			}
			else
			{
				chip.BackgroundColor = Res("BgSurface");
				chip.BorderColor = Res("BorderDefault");
				chip.TextColor = Res("InkPrimary");
				chip.FontFamily = "PoppinsRegular";
			}
		}
	}

	private async void OnOptionHeaderClicked(object? sender, EventArgs e)
	{
		int g = (int)((Button)sender!).CommandParameter;
		VerticalStackLayout drawer = drawers[g];

		if (drawer.IsVisible)
		{
			await Task.WhenAll(
				chevrons[g].RotateTo(0, Motion.AccordionToggle, Motion.InOut),
				drawer.FadeTo(0, Motion.AccordionToggle, Motion.InOut));
			drawer.IsVisible = false;
		}
		else
		{
			drawer.Opacity = 0;
			drawer.IsVisible = true;
			await Task.WhenAll(
				chevrons[g].RotateTo(180, Motion.AccordionToggle, Motion.InOut),
				drawer.FadeTo(1, Motion.AccordionToggle, Motion.InOut));
		}
	}

	private async void OnChipClicked(object? sender, EventArgs e)
	{
		int[] position = (int[])((Button)sender!).CommandParameter;
		int g = position[0];
		int c = position[1];

		selected[g] = c;
		UpdateRow(g);
		UpdateTotal();

		// Selecting a chip collapses its row
		await Task.WhenAll(
			chevrons[g].RotateTo(0, Motion.ChipSelect, Motion.InOut),
			drawers[g].FadeTo(0, Motion.ChipSelect, Motion.InOut));
		drawers[g].IsVisible = false;
	}

	private async void OnMinusClicked(object sender, EventArgs e)
	{
		if (quantity <= MinQuantity)
			return;
		quantity--;
		UpdateQuantity();
		await AnimateCount();
	}

	private async void OnPlusClicked(object sender, EventArgs e)
	{
		if (quantity >= MaxQuantity)
			return;
		quantity++;
		UpdateQuantity();
		await AnimateCount();
	}

	private async Task AnimateCount()
	{
		quantityLabel.Opacity = 0.4;
		await quantityLabel.FadeTo(1, Motion.Quantity, Motion.InOut);
	}

	private void UpdateQuantity()
	{
		quantityLabel.Text = quantity.ToString();
		// At the limits the button turns grey (disabled look from the DS "Quantity" sheet)
		minusButton.BackgroundColor = quantity <= MinQuantity ? Res("InkSecondary") : Res("Coral");
		plusButton.BackgroundColor = quantity >= MaxQuantity ? Res("InkSecondary") : Res("Coral");
		UpdateTotal();
	}

	private void UpdateTotal()
	{
		if (currentDish == null)
			return;

		decimal unit = currentDish.Price;
		for (int g = 0; g < currentDish.Options.Count; g++)
			unit += currentDish.Options[g].Choices[selected[g]].Price;

		addToOrderButton.Text = $"Add to Order  •  ₱{unit * quantity:0.00}";
	}

	private async void OnAddToOrderClicked(object sender, EventArgs e)
	{
		if (currentDish == null)
			return;

		await App.Order.Add(currentDish, selected, quantity); // saved to ActiveCartItems

		await Task.WhenAll(
			dishSheet.TranslateTo(0, 740, Motion.AddToOrder, Motion.AddToOrderEasing),
			sheetBackdrop.FadeTo(0, Motion.AddToOrder, Motion.AddToOrderEasing));
		sheetLayer.IsVisible = false;

		RefreshActiveOrderBar();
	}

	// ===================== Staff Drawer =====================

	// Figma's chip order; any other allergen follows alphabetically
	static readonly string[] AllergenOrder = { "Soy", "Gluten", "Sesame", "Peanut", "Peanuts", "Chili Oil", "Dairy", "Egg" };

	private async void OnMenuClicked(object sender, EventArgs e)
	{
		// Figma: MOVE_IN from the left, 250ms EASE_OUT, no backdrop
		await LoadDrawer();
		drawerLayer.TranslationX = -411;
		drawerLayer.IsVisible = true;
		await drawerLayer.TranslateTo(0, 0, 250, Easing.CubicOut);
	}

	private void OnCloseDrawerClicked(object sender, EventArgs e)
	{
		// Figma: close is instant
		drawerLayer.IsVisible = false;
	}

	/// <summary>Reloads the sold-out products and the allergen list from SQLite.</summary>
	private async Task LoadDrawer()
	{
		try
		{
			List<Data.MenuItems> products = await App.Db.GetAdminProducts();
			List<Data.Categories> categories = await App.Db.GetCategories();

			// --- Sold Out ---
			List<Data.MenuItems> soldOut = products.Where(p => !p.IsAvailable).ToList();
			soldOutCountLabel.Text = soldOut.Count == 1 ? "1 item" : $"{soldOut.Count} items";
			soldOutRows.Children.Clear();
			if (soldOut.Count == 0)
			{
				// Not in Figma: shown when every dish is available
				soldOutRows.Children.Add(new Label
				{
					Text = "All dishes available",
					FontSize = 12,
					HeightRequest = 18,
					VerticalTextAlignment = TextAlignment.Center,
					TextColor = Res("InkMuted")
				});
			}
			foreach (Data.MenuItems item in soldOut)
			{
				Data.Categories? category = categories.FirstOrDefault(c => c.Id == item.CategoryId);
				soldOutRows.Children.Add(MakeSoldOutRow(item, category != null ? category.Name : ""));
			}

			// --- Common Allergens: union over the menu, Figma order first ---
			List<string> allergens = new List<string>();
			foreach (Data.MenuItems item in products)
				foreach (string allergen in Data.FunkaDatabase.GetAllergens(item))
					if (!allergens.Contains(allergen))
						allergens.Add(allergen);
			List<string> ordered = AllergenOrder.Where(a => allergens.Contains(a)).ToList();
			ordered.AddRange(allergens.Where(a => !AllergenOrder.Contains(a)).OrderBy(a => a));

			// Wrap the chips into lines that fit 363 wide (rough width: ~6 per character + 24 padding)
			allergenLines.Children.Clear();
			HorizontalStackLayout line = new HorizontalStackLayout { Spacing = 8 };
			double lineWidth = 0;
			foreach (string allergen in ordered)
			{
				double chipWidth = allergen.Length * 6 + 24;
				if (lineWidth > 0 && lineWidth + 8 + chipWidth > 363)
				{
					allergenLines.Children.Add(line);
					line = new HorizontalStackLayout { Spacing = 8 };
					lineWidth = 0;
				}
				line.Children.Add(MakeAllergenChip(allergen));
				lineWidth += (lineWidth > 0 ? 8 : 0) + chipWidth;
			}
			allergenLines.Children.Add(line);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[HomePage.LoadDrawer] {ex}");
			await DisplayAlertAsync("Error", "Could not load the staff drawer.", "OK");
		}
	}

	/// <summary>Sold-out row: image 40 (55%), name 14 + category 12 (gap 2), "Unavailable" at the right; gap 12.</summary>
	private Grid MakeSoldOutRow(Data.MenuItems item, string categoryName)
	{
		Grid row = new Grid { HeightRequest = 41, ColumnSpacing = 12 };
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = 40 });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Image image = new Image
		{
			Source = item.ImageKey,
			WidthRequest = 40,
			HeightRequest = 40,
			Opacity = 0.55,
			Aspect = Aspect.AspectFit,
			VerticalOptions = LayoutOptions.Center
		};

		VerticalStackLayout text = new VerticalStackLayout { Spacing = 2 };
		text.Children.Add(new Label
		{
			Text = item.Name,
			FontFamily = "PoppinsMedium",
			FontSize = 14,
			HeightRequest = 21,
			VerticalTextAlignment = TextAlignment.Center
		});
		text.Children.Add(new Label
		{
			Text = categoryName,
			FontSize = 12,
			HeightRequest = 18,
			VerticalTextAlignment = TextAlignment.Center,
			TextColor = Res("InkMuted")
		});

		Label unavailable = new Label
		{
			Text = "Unavailable",
			FontSize = 12,
			HeightRequest = 18,
			VerticalTextAlignment = TextAlignment.Center,
			VerticalOptions = LayoutOptions.Center,
			TextColor = Res("InkMuted")
		};

		row.Add(image, 0, 0);
		row.Add(text, 1, 0);
		row.Add(unavailable, 2, 0);
		return row;
	}

	/// <summary>Allergen chip: BgSubtle pill, padding 5,12, Regular 12/18 secondary text.</summary>
	private Border MakeAllergenChip(string text)
	{
		return new Border
		{
			Padding = new Thickness(12, 5),
			StrokeThickness = 0,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
			BackgroundColor = Res("BgSubtle"),
			Content = new Label
			{
				Text = text,
				FontSize = 12,
				HeightRequest = 18,
				VerticalTextAlignment = TextAlignment.Center,
				TextColor = Res("InkSecondary")
			}
		};
	}

	// ----- Sign Out popup (Figma: DISSOLVE 200ms, backdrop 25%, tap outside closes) -----

	private async void OnSignOutClicked(object sender, EventArgs e)
	{
		signOutLayer.Opacity = 0;
		signOutLayer.IsVisible = true;
		await signOutLayer.FadeTo(1, Motion.Dissolve, Motion.InOut);
	}

	private void OnCancelSignOutClicked(object sender, EventArgs e)
	{
		signOutLayer.IsVisible = false;
	}

	private async void OnConfirmSignOutClicked(object sender, EventArgs e)
	{
		try
		{
			// Close both layers first so Home is clean for the next cashier
			signOutLayer.IsVisible = false;
			drawerLayer.IsVisible = false;
			await App.Order.SignOut();
			await Shell.Current.GoToAsync("//login", false);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[HomePage.OnConfirmSignOutClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not complete sign-out.", "OK");
		}
	}

	// Looks up a color token from Colors.xaml (or this page's resources)
	private Color Res(string key)
	{
		if (Resources.TryGetValue(key, out object value))
			return (Color)value;
		return (Color)Application.Current!.Resources[key];
	}

#if DEBUG
	// Design comparison only (DebugScreens): put the page in the given state.
	public async Task DebugShow(string state)
	{
		if (state.StartsWith("sheet:"))
		{
			// Open the dish sheet without the slide-in animation (final state)
			string dishName = state.Substring("sheet:".Length);
			List<Dish> menu = await App.Db.GetMenu("", "");
			ShowDish(menu.First(d => d.Name == dishName));
			dishSheet.TranslationY = 0;
			sheetBackdrop.Opacity = 1;
			sheetLayer.IsVisible = true;
		}
		else if (state == "drawer" || state == "signout")
		{
			// Staff Drawer open (and the Sign Out popup), without animations
			await ShowProducts();
			await LoadDrawer();
			drawerLayer.TranslationX = 0;
			drawerLayer.IsVisible = true;
			if (state == "signout")
			{
				signOutLayer.Opacity = 1;
				signOutLayer.IsVisible = true;
			}
		}
		else if (state != "")
		{
			await SelectCategory(Enum.Parse<Category>(state));
		}
		else
		{
			await ShowProducts();
		}

		// "active": DebugScreens filled the cart before calling this
		RefreshActiveOrderBar();
	}
#endif
}
