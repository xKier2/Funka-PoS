using System.Globalization;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class ProductEditorPage : ContentPage
{
	// Which product the editor opens: its MenuItems.Id, or 0 for Add Product. Set before GoToAsync("product-editor").
	public static int ProductId { get; set; }

	const double KnobTravel = 18;   // 40 track - 2 x 3 padding - 16 knob
	const double FlowWidth = 337;   // inner width of the General Information card
	const double ChipFlowWidth = 341; // inner width of a group card

	private bool loaded;
	private MenuItems item = new MenuItems();
	private List<Categories> categories = new List<Categories>();
	private List<ProductGroupEdit> groups = new List<ProductGroupEdit>();
	private List<string> allergens = new List<string>();
	private int categoryId;
	private bool available = true;

	// Inline group editor (not in Figma): which group is open (-1 = none, groups.Count = a new group) and its working copy
	private int editIndex = -1;
	private string draftName = "";
	private string draftMode = "single";
	private List<MenuOptionChoices> draftChoices = new List<MenuOptionChoices>();
	private Entry? draftNameEntry;
	private List<Entry> draftLabelEntries = new List<Entry>();
	private List<Entry> draftPriceEntries = new List<Entry>();

	public ProductEditorPage()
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
		if (loaded)
			return;
		loaded = true;
		try
		{
			await Load();
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[ProductEditorPage.OnNavigatedTo] {ex}");
			await DisplayAlertAsync("Product", "Could not load the product.", "OK");
		}
	}

	private async Task Load()
	{
		categories = await App.Db.GetCategories();
		bool isNew = ProductId == 0;

		if (isNew)
		{
			item = new MenuItems { IsAvailable = true };
			groups = new List<ProductGroupEdit>();
		}
		else
		{
			MenuItems? found = await App.Db.GetProduct(ProductId);
			if (found == null)
				throw new Exception(App.Db.StatusMessage);
			item = found;
			groups = await App.Db.GetProductGroups(ProductId);
		}
		allergens = FunkaDatabase.GetAllergens(item);
		categoryId = item.CategoryId;
		available = item.IsAvailable;

		// Edit vs Add differences (Figma frames)
		TitleLabel.Text = isNew ? "Add Product" : "Edit Product";
		SubtitleLabel.Text = isNew ? "New menu item" : $"{item.Name} • {CategoryName(categoryId)}";
		DeleteCircle.IsVisible = !isNew;
		DeleteButton.IsVisible = !isNew;
		StatusSection.IsVisible = !isNew;
		AllergenLabelEdit.IsVisible = !isNew;
		AllergenHeaderAdd.IsVisible = isNew;
		AvailableDivider.IsVisible = isNew;
		AvailableRow.IsVisible = isNew;
		SaveLabel.Text = isNew ? "Create Product" : "Save Changes";
		ContentStack.Padding = new Thickness(20, 18, 20, isNew ? 20 : 24);

		if (!isNew)
		{
			NameEntry.Text = item.Name;
			PriceEntry.Text = "₱ " + item.BasePrice.ToString("0.00", CultureInfo.InvariantCulture);
			SubtitleEntry.Text = item.HeroSubtitle != "" ? item.HeroSubtitle : item.Subtitle;
			ProductImage.Source = item.ImageKey;
		}
		UpdateFieldFont(NameEntry);
		UpdateFieldFont(PriceEntry);
		UpdateFieldFont(SubtitleEntry);
		UpdateFieldFont(AllergenEntry);

		ShowCategory();
		BuildCategoryRows();
		BuildAllergens();
		BuildGroups();
		await SetToggles(false);
	}

	// ---------- Header / bottom bar ----------

	private async void OnBackClicked(object sender, EventArgs e)
	{
		await Shell.Current.GoToAsync("..", false);
	}

	private async void OnDeleteClicked(object sender, EventArgs e)
	{
		bool confirm = await DisplayAlertAsync("Delete Product",
			$"Remove {item.Name} from the menu? Past orders keep their copy.", "Delete", "Cancel");
		if (!confirm)
			return;
		try
		{
			await App.Db.DeleteProduct(item.Id);
			await Shell.Current.GoToAsync("..", false);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[ProductEditorPage.OnDeleteClicked] {ex}");
			await DisplayAlertAsync("Delete Product", "Could not delete the product.", "OK");
		}
	}

	private async void OnSaveClicked(object sender, EventArgs e)
	{
		try
		{
			// An open group editor is applied first
			if (editIndex >= 0)
				ApplyDraft();

			string cleanName = InputGuard.SanitizeText(NameEntry.Text, InputGuard.MaxProductNameLength);
			if (cleanName == "")
				throw new InvalidOperationException("Enter a valid product name.");

			if (!InputGuard.TryParseMoney(PriceEntry.Text, 1.00m, InputGuard.MaxUnitPrice, out decimal basePrice))
				throw new InvalidOperationException($"Enter a valid base price between ₱1.00 and ₱{InputGuard.MaxUnitPrice:N2}.");

			item.Name = cleanName;
			// The field is the dish description (HeroSubtitle, as in Figma); a new product also uses it as its card subtitle
			item.HeroSubtitle = InputGuard.SanitizeText(SubtitleEntry.Text, InputGuard.MaxSubtitleLength);
			if (item.Id == 0 || item.Subtitle == "")
				item.Subtitle = item.HeroSubtitle;
			item.CategoryId = categoryId;
			item.BasePrice = basePrice;
			item.IsAvailable = available;
			FunkaDatabase.SetAllergens(item, allergens);

			foreach (var g in groups)
				FixDefaults(g);

			int id = await App.Db.SaveProduct(item, groups);
			if (id == 0)
				throw new InvalidOperationException(App.Db.StatusMessage);
			await Shell.Current.GoToAsync("..", false);
		}
		catch (InvalidOperationException ex)
		{
			await DisplayAlertAsync(ProductId == 0 ? "Create Product" : "Save Changes", ex.Message, "OK");
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[ProductEditorPage.OnSaveClicked] {ex}");
			await DisplayAlertAsync(ProductId == 0 ? "Create Product" : "Save Changes", "Could not save the product.", "OK");
		}
	}

	private static decimal ParsePrice(string? text)
	{
		if (InputGuard.TryParseMoney(text, 0m, InputGuard.MaxUnitPrice, out decimal value))
			return value;
		return 0m;
	}

	// ---------- Inputs ----------

	private void OnFieldTextChanged(object sender, TextChangedEventArgs e)
	{
		UpdateFieldFont((Entry)sender);
	}

	// Figma: filled text is Medium, placeholder text Regular
	private static void UpdateFieldFont(Entry entry)
	{
		entry.FontFamily = string.IsNullOrEmpty(entry.Text) ? "PoppinsRegular" : "PoppinsMedium";
	}

	// ---------- Available on POS toggle ----------

	private async void OnAvailableClicked(object sender, EventArgs e)
	{
		available = !available;
		await SetToggles(true);
	}

	private async Task SetToggles(bool animate)
	{
		Color track = available ? Res("Success") : Res("BorderStrong");
		StatusTrack.BackgroundColor = track;
		NewTrack.BackgroundColor = track;
		double x = available ? KnobTravel : 0;
		if (animate)
		{
			await Task.WhenAll(
				StatusKnob.TranslateTo(x, 0, Motion.ChipSelect, Motion.InOut),
				NewKnob.TranslateTo(x, 0, Motion.ChipSelect, Motion.InOut));
		}
		else
		{
			StatusKnob.TranslationX = x;
			NewKnob.TranslationX = x;
		}
	}

	// ---------- Category dropdown (inline list, not in Figma) ----------

	private string CategoryName(int id)
	{
		var c = categories.FirstOrDefault(x => x.Id == id);
		return c == null ? "" : c.Name;
	}

	private void ShowCategory()
	{
		string name = CategoryName(categoryId);
		bool chosen = name != "";
		CategoryLabel.Text = chosen ? name : "Select...";
		CategoryLabel.FontFamily = chosen ? "PoppinsMedium" : "PoppinsRegular";
		CategoryLabel.TextColor = chosen ? Res("InkPrimary") : Res("InkMuted");
	}

	private void BuildCategoryRows()
	{
		CategoryRows.Children.Clear();
		foreach (var c in categories.Where(x => x.IsActive))
		{
			bool selected = c.Id == categoryId;
			Grid row = new Grid { HeightRequest = 36, Padding = new Thickness(14, 0) };
			row.Children.Add(new Label
			{
				Text = c.Name,
				FontFamily = selected ? "PoppinsSemiBold" : "PoppinsMedium",
				FontSize = 13,
				HeightRequest = 20,
				VerticalTextAlignment = TextAlignment.Center,
				VerticalOptions = LayoutOptions.Center,
				TextColor = selected ? Res("Coral") : Res("InkPrimary")
			});
			if (selected)
			{
				row.Children.Add(new Image
				{
					Source = "ic_check_coral.png",
					WidthRequest = 14,
					HeightRequest = 14,
					HorizontalOptions = LayoutOptions.End,
					VerticalOptions = LayoutOptions.Center
				});
			}
			Button tap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CommandParameter = c.Id };
			tap.Clicked += OnCategoryChosen;
			row.Children.Add(tap);
			CategoryRows.Children.Add(row);
		}
	}

	private async void OnCategoryClicked(object sender, EventArgs e)
	{
		if (CategoryList.IsVisible)
		{
			await CloseCategoryList();
			return;
		}
		CategoryList.IsVisible = true;
		await Task.WhenAll(
			CategoryList.FadeTo(1, Motion.Dissolve, Motion.InOut),
			CategoryChevron.RotateTo(180, Motion.Dissolve, Motion.InOut));
	}

	private async void OnCategoryChosen(object sender, EventArgs e)
	{
		categoryId = (int)((Button)sender).CommandParameter;
		ShowCategory();
		BuildCategoryRows();
		await CloseCategoryList();
	}

	private async Task CloseCategoryList()
	{
		await Task.WhenAll(
			CategoryList.FadeTo(0, Motion.Dissolve, Motion.InOut),
			CategoryChevron.RotateTo(0, Motion.Dissolve, Motion.InOut));
		CategoryList.IsVisible = false;
	}

	// ---------- Allergens ----------

	private void BuildAllergens()
	{
		bool isNew = ProductId == 0;
		AllergenFlow.Children.Clear();
		HorizontalStackLayout line = new HorizontalStackLayout { Spacing = 6 };
		double lineWidth = 0;

		List<View> chips = new List<View>();
		for (int i = 0; i < allergens.Count; i++)
			chips.Add(MakeAllergenChip(allergens[i], i));
		if (!isNew)
			chips.Add(MakeAddChip());

		for (int i = 0; i < chips.Count; i++)
		{
			// Rough chip width: ~6 per character (Medium 11) + 20 padding; start a new line when full
			string text = i < allergens.Count ? allergens[i] + " ×" : "+ Add";
			double chipWidth = text.Length * 6 + 20;
			if (lineWidth > 0 && lineWidth + 6 + chipWidth > FlowWidth)
			{
				AllergenFlow.Children.Add(line);
				line = new HorizontalStackLayout { Spacing = 6 };
				lineWidth = 0;
			}
			line.Children.Add(chips[i]);
			lineWidth += (lineWidth > 0 ? 6 : 0) + chipWidth;
		}
		if (line.Children.Count > 0)
			AllergenFlow.Children.Add(line);
		AllergenFlow.IsVisible = AllergenFlow.Children.Count > 0;
	}

	// Warning-soft chip 25 high (padding 4,10), "Soy ×"; tapping removes it
	private View MakeAllergenChip(string name, int index)
	{
		Grid chip = new Grid();
		chip.Children.Add(new Border
		{
			HeightRequest = 25,
			Padding = new Thickness(10, 4),
			StrokeThickness = 0,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12.5 },
			BackgroundColor = Res("WarningSoft"),
			Content = new Label
			{
				Text = name + " ×",
				FontFamily = "PoppinsMedium",
				FontSize = 11,
				HeightRequest = 17,
				VerticalTextAlignment = TextAlignment.Center,
				TextColor = Res("Warning")
			}
		});
		Button tap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CommandParameter = index };
		tap.Clicked += OnRemoveAllergenClicked;
		chip.Children.Add(tap);
		return chip;
	}

	// Outline chip 27 high: "+ Add"
	private View MakeAddChip()
	{
		Grid chip = new Grid { VerticalOptions = LayoutOptions.Start };
		chip.Children.Add(new Border
		{
			HeightRequest = 27,
			Padding = new Thickness(10, 4),
			Stroke = Res("BorderDefault"),
			StrokeThickness = 1,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 13.5 },
			BackgroundColor = Res("BgCanvas"),
			Content = new Label
			{
				Text = "+ Add",
				FontFamily = "PoppinsMedium",
				FontSize = 11,
				HeightRequest = 17,
				VerticalTextAlignment = TextAlignment.Center,
				TextColor = Res("InkSecondary")
			}
		});
		Button tap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0 };
		tap.Clicked += OnAddAllergenClicked;
		chip.Children.Add(tap);
		return chip;
	}

	private void OnRemoveAllergenClicked(object sender, EventArgs e)
	{
		int index = (int)((Button)sender).CommandParameter;
		if (index < allergens.Count)
			allergens.RemoveAt(index);
		BuildAllergens();
	}

	private async void OnAddAllergenClicked(object sender, EventArgs e)
	{
		AllergenEntry.Text = "";
		AllergenInputRow.Opacity = 0;
		AllergenInputRow.IsVisible = true;
		await AllergenInputRow.FadeTo(1, Motion.Dissolve, Motion.InOut);
		AllergenEntry.Focus();
	}

	private async void OnAllergenSubmitClicked(object sender, EventArgs e)
	{
		string name = InputGuard.SanitizeText(AllergenEntry.Text, InputGuard.MaxAllergenLength);
		if (name != "" && allergens.Count < 20 && !allergens.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase)))
		{
			allergens.Add(name);
			BuildAllergens();
		}
		await HideAllergenInput();
	}

	private async void OnAllergenCancelClicked(object sender, EventArgs e)
	{
		await HideAllergenInput();
	}

	private async Task HideAllergenInput()
	{
		await AllergenInputRow.FadeTo(0, Motion.Dissolve, Motion.InOut);
		AllergenInputRow.IsVisible = false;
		AllergenEntry.Text = "";
	}

	// ---------- Option groups ----------

	private void BuildGroups()
	{
		OptionsHeading.Text = groups.Count > 0 ? $"OPTIONS & ADD-ONS ({groups.Count})" : "OPTIONS & ADD-ONS";
		bool empty = groups.Count == 0 && editIndex < 0;
		EmptyCard.IsVisible = empty;
		GroupList.IsVisible = !empty;
		OptionsSection.Spacing = empty ? 8 : 10; // Add frame: gap 8 above the empty card

		GroupList.Children.Clear();
		draftLabelEntries.Clear();
		draftPriceEntries.Clear();
		for (int g = 0; g < groups.Count; g++)
		{
			if (g == editIndex)
				GroupList.Children.Add(MakeGroupEditor());
			else
				GroupList.Children.Add(MakeGroupCard(groups[g], g));
		}
		if (editIndex == groups.Count)
			GroupList.Children.Add(MakeGroupEditor());
	}

	private Border MakeCard()
	{
		return new Border
		{
			Padding = new Thickness(14),
			Stroke = Res("BorderDefault"),
			StrokeThickness = 1,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
			BackgroundColor = Res("BgSurface"),
			Shadow = (Shadow)Application.Current!.Resources["Elevation"]
		};
	}

	/// <summary>Group card (padding 14, gap 10): name + Single/Multi tag, edit/delete icons, then choice chips.</summary>
	private Border MakeGroupCard(ProductGroupEdit group, int g)
	{
		// Header row 20: name SemiBold 13 + tag (gap 8); icons 14 (gap 10) on the right
		HorizontalStackLayout left = new HorizontalStackLayout { Spacing = 8, VerticalOptions = LayoutOptions.Center };
		left.Children.Add(new Label
		{
			Text = group.Group.Name,
			FontFamily = "PoppinsSemiBold",
			FontSize = 13,
			HeightRequest = 20,
			VerticalTextAlignment = TextAlignment.Center
		});
		left.Children.Add(new Border
		{
			HeightRequest = 19,
			Padding = new Thickness(7, 2),
			StrokeThickness = 0,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 },
			BackgroundColor = Res("BgSubtle"),
			VerticalOptions = LayoutOptions.Center,
			Content = new Label
			{
				Text = group.Group.SelectionMode == "multi" ? "Multi" : "Single",
				FontFamily = "PoppinsMedium",
				FontSize = 10,
				HeightRequest = 15,
				VerticalTextAlignment = TextAlignment.Center,
				TextColor = Res("InkSecondary")
			}
		});

		// Icon buttons: 24 tap area around each 14 icon (margin -5 keeps the 14 + 10 + 14 layout)
		ImageButton edit = new ImageButton
		{
			Source = "ic_edit_ink2.png",
			WidthRequest = 24,
			HeightRequest = 24,
			Padding = new Thickness(5),
			Margin = new Thickness(-5),
			BorderWidth = 0,
			BackgroundColor = Colors.Transparent,
			CommandParameter = g
		};
		edit.Clicked += OnEditGroupClicked;
		ImageButton delete = new ImageButton
		{
			Source = "ic_trash_muted.png",
			WidthRequest = 24,
			HeightRequest = 24,
			Padding = new Thickness(5),
			Margin = new Thickness(-5),
			BorderWidth = 0,
			BackgroundColor = Colors.Transparent,
			CommandParameter = g
		};
		delete.Clicked += OnDeleteGroupClicked;
		HorizontalStackLayout icons = new HorizontalStackLayout
		{
			Spacing = 10,
			HorizontalOptions = LayoutOptions.End,
			VerticalOptions = LayoutOptions.Center
		};
		icons.Children.Add(edit);
		icons.Children.Add(delete);

		Grid header = new Grid { HeightRequest = 20 };
		header.Children.Add(left);
		header.Children.Add(icons);

		// Choice chips 27 high (padding 4,9, radius 8, gap 6), wrapped into lines
		VerticalStackLayout flow = new VerticalStackLayout { Spacing = 6 };
		HorizontalStackLayout line = new HorizontalStackLayout { Spacing = 6 };
		double lineWidth = 0;
		foreach (var c in group.Choices)
		{
			string text = ChoiceText(c);
			double chipWidth = text.Length * 5.7 + 20; // ~5.7 per character (11 px) + 18 padding + 2 stroke
			if (lineWidth > 0 && lineWidth + 6 + chipWidth > ChipFlowWidth)
			{
				flow.Children.Add(line);
				line = new HorizontalStackLayout { Spacing = 6 };
				lineWidth = 0;
			}
			line.Children.Add(MakeChoiceChip(text, c.IsDefault));
			lineWidth += (lineWidth > 0 ? 6 : 0) + chipWidth;
		}
		flow.Children.Add(line);

		VerticalStackLayout stack = new VerticalStackLayout { Spacing = 10 };
		stack.Children.Add(header);
		stack.Children.Add(flow);

		Border card = MakeCard();
		card.Content = stack;
		return card;
	}

	// "Solo (Default)" or "Sharing +₱180"
	private static string ChoiceText(MenuOptionChoices c)
	{
		if (c.IsDefault)
			return $"{c.Label} (Default)";
		if (c.PriceDelta > 0 && !c.Label.Contains("₱")) // seeded labels already carry their price
			return $"{c.Label} +₱{c.PriceDelta:0.##}";
		return c.Label;
	}

	private Border MakeChoiceChip(string text, bool isDefault)
	{
		return new Border
		{
			HeightRequest = 27,
			Padding = new Thickness(9, 4),
			Stroke = isDefault ? Res("CoralBorder") : Res("BorderDefault"),
			StrokeThickness = 1,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
			BackgroundColor = isDefault ? Res("CoralSoft") : Res("BgCanvas"),
			Content = new Label
			{
				Text = text,
				FontFamily = isDefault ? "PoppinsSemiBold" : "PoppinsRegular",
				FontSize = 11,
				HeightRequest = 17,
				VerticalTextAlignment = TextAlignment.Center,
				TextColor = isDefault ? Res("Coral") : Res("InkSecondary")
			}
		};
	}

	private async void OnDeleteGroupClicked(object sender, EventArgs e)
	{
		int g = (int)((ImageButton)sender).CommandParameter;
		if (g >= groups.Count)
			return;
		bool confirm = await DisplayAlertAsync("Delete Group",
			$"Remove the \"{groups[g].Group.Name}\" option group? It is removed when you save.", "Delete", "Cancel");
		if (!confirm)
			return;
		if (editIndex == g)
			editIndex = -1;
		else if (editIndex > g)
			editIndex--;
		groups.RemoveAt(g);
		BuildGroups();
	}

	private void OnEditGroupClicked(object sender, EventArgs e)
	{
		OpenEditor((int)((ImageButton)sender).CommandParameter);
	}

	private void OnAddGroupClicked(object sender, EventArgs e)
	{
		OpenEditor(groups.Count);
	}

	private void OpenEditor(int g)
	{
		editIndex = g;
		draftChoices = new List<MenuOptionChoices>();
		if (g < groups.Count)
		{
			draftName = groups[g].Group.Name;
			draftMode = groups[g].Group.SelectionMode == "multi" ? "multi" : "single";
			foreach (var c in groups[g].Choices)
				draftChoices.Add(new MenuOptionChoices { Label = c.Label, PriceDelta = c.PriceDelta, IsDefault = c.IsDefault });
		}
		else
		{
			draftName = "";
			draftMode = "single";
			draftChoices.Add(new MenuOptionChoices { IsDefault = true });
			draftChoices.Add(new MenuOptionChoices());
		}
		BuildGroups();
	}

	// ---------- Inline group editor (not in Figma) ----------

	/// <summary>Editor card in the group card's look: name input, Single/Multi segmented control,
	/// choice rows (label, price delta, Default marker for single groups, remove), "+ Add choice", Cancel / Done.</summary>
	private Border MakeGroupEditor()
	{
		VerticalStackLayout stack = new VerticalStackLayout { Spacing = 10 };

		stack.Children.Add(new Label
		{
			Text = editIndex < groups.Count ? "Edit Option Group" : "New Option Group",
			FontFamily = "PoppinsSemiBold",
			FontSize = 13,
			HeightRequest = 20,
			VerticalTextAlignment = TextAlignment.Center
		});

		// Group name
		draftNameEntry = MakeEntry(draftName, "Group name (e.g. Spicy Level)", 13, InputGuard.MaxGroupNameLength);
		stack.Children.Add(MakeInputBox(draftNameEntry, 40));

		// Single / Multi segmented control (same as Settings' Default Order Type)
		Grid segments = new Grid { HeightRequest = 27, ColumnSpacing = 2 };
		segments.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		segments.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		AddSegment(segments, 0, "Single", "single");
		AddSegment(segments, 1, "Multi", "multi");
		stack.Children.Add(new Border
		{
			Padding = new Thickness(3),
			StrokeThickness = 0,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 9 },
			BackgroundColor = Res("BgSubtle"),
			Content = segments
		});

		// Choices
		stack.Children.Add(new Label
		{
			Text = draftMode == "single" ? "Choices (tap Default to pick the pre-selected one)" : "Choices",
			FontFamily = "PoppinsMedium",
			FontSize = 11,
			HeightRequest = 17,
			VerticalTextAlignment = TextAlignment.Center,
			TextColor = Res("InkSecondary")
		});
		draftLabelEntries.Clear();
		draftPriceEntries.Clear();
		for (int i = 0; i < draftChoices.Count; i++)
			stack.Children.Add(MakeChoiceRow(i));

		// "+ Add choice" coral link
		Grid addChoice = new Grid { HeightRequest = 17, HorizontalOptions = LayoutOptions.Start };
		addChoice.Children.Add(new Label
		{
			Text = "+ Add choice",
			FontFamily = "PoppinsSemiBold",
			FontSize = 11,
			HeightRequest = 17,
			VerticalTextAlignment = TextAlignment.Center,
			TextColor = Res("Coral")
		});
		Button addTap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0 };
		addTap.Clicked += OnAddChoiceClicked;
		addChoice.Children.Add(addTap);
		stack.Children.Add(addChoice);

		// Cancel (outline) / Done (coral) pills, 36 high
		Grid actions = new Grid { HeightRequest = 36, ColumnSpacing = 10 };
		actions.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		actions.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		AddPill(actions, 0, "Cancel", false, OnEditorCancelClicked);
		AddPill(actions, 1, "Done", true, OnEditorDoneClicked);
		stack.Children.Add(actions);

		Border card = MakeCard();
		card.Stroke = Res("CoralBorder"); // the open editor is outlined like a selected item
		card.Content = stack;
		return card;
	}

	private Entry MakeEntry(string text, string placeholder, double size, int maxLength = 40)
	{
		Entry entry = new Entry
		{
			Text = text,
			Placeholder = placeholder,
			FontSize = size,
			MaxLength = maxLength,
			TextColor = Res("InkPrimary"),
			PlaceholderColor = Res("InkMuted"),
			VerticalOptions = LayoutOptions.Center
		};
		UpdateFieldFont(entry);
		entry.TextChanged += OnFieldTextChanged;
		return entry;
	}

	// Input box like the form fields (radius 12, canvas, 1px stroke); 3 left because of the Windows Entry padding
	private Border MakeInputBox(View content, double height)
	{
		return new Border
		{
			HeightRequest = height,
			Padding = new Thickness(3, 0, 10, 0),
			Stroke = Res("BorderDefault"),
			StrokeThickness = 1,
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
			BackgroundColor = Res("BgCanvas"),
			Content = content
		};
	}

	private void AddSegment(Grid segments, int column, string text, string mode)
	{
		bool on = draftMode == mode;
		Border tab = new Border
		{
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 7 },
			StrokeThickness = 1,
			Stroke = on ? Res("CoralBorder") : Colors.Transparent,
			BackgroundColor = on ? Res("BgSurface") : Colors.Transparent,
			Content = new Label
			{
				Text = text,
				FontFamily = on ? "PoppinsSemiBold" : "PoppinsMedium",
				FontSize = 11,
				HeightRequest = 17,
				VerticalTextAlignment = TextAlignment.Center,
				HorizontalOptions = LayoutOptions.Center,
				VerticalOptions = LayoutOptions.Center,
				TextColor = on ? Res("Coral") : Res("InkSecondary")
			}
		};
		Button tap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CommandParameter = mode };
		tap.Clicked += OnModeClicked;
		Grid.SetColumn(tab, column);
		Grid.SetColumn(tap, column);
		segments.Children.Add(tab);
		segments.Children.Add(tap);
	}

	// One choice row (36): label input, price input, Default marker (single groups), remove
	private Grid MakeChoiceRow(int i)
	{
		MenuOptionChoices c = draftChoices[i];
		Grid row = new Grid { HeightRequest = 36, ColumnSpacing = 6 };
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
		row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(84)));
		row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
		row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(24)));

		Entry label = MakeEntry(c.Label, "Choice", 12, InputGuard.MaxChoiceLabelLength);
		draftLabelEntries.Add(label);
		Border labelBox = MakeInputBox(label, 36);
		row.Children.Add(labelBox);

		Entry price = MakeEntry(c.PriceDelta > 0 ? c.PriceDelta.ToString("0.##", CultureInfo.InvariantCulture) : "", "+₱ 0", 12, 10);
		price.Keyboard = Keyboard.Numeric;
		draftPriceEntries.Add(price);
		Border priceBox = MakeInputBox(price, 36);
		Grid.SetColumn(priceBox, 1);
		row.Children.Add(priceBox);

		if (draftMode == "single")
		{
			Grid marker = new Grid { VerticalOptions = LayoutOptions.Center };
			marker.Children.Add(MakeChoiceChip("Default", c.IsDefault));
			Button tap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0, CommandParameter = i };
			tap.Clicked += OnDefaultClicked;
			marker.Children.Add(tap);
			Grid.SetColumn(marker, 2);
			row.Children.Add(marker);
		}

		ImageButton remove = new ImageButton
		{
			Source = "ic_x_muted.png",
			WidthRequest = 24,
			HeightRequest = 24,
			Padding = new Thickness(5),
			BorderWidth = 0,
			BackgroundColor = Colors.Transparent,
			VerticalOptions = LayoutOptions.Center,
			CommandParameter = i
		};
		remove.Clicked += OnRemoveChoiceClicked;
		Grid.SetColumn(remove, 3);
		row.Children.Add(remove);
		return row;
	}

	private void AddPill(Grid grid, int column, string text, bool coral, EventHandler clicked)
	{
		Border pill = new Border
		{
			StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
			StrokeThickness = coral ? 0 : 1,
			Stroke = Res("BorderDefault"),
			BackgroundColor = coral ? Res("Coral") : Res("BgCanvas"),
			Content = new Label
			{
				Text = text,
				FontFamily = coral ? "PoppinsSemiBold" : "PoppinsMedium",
				FontSize = 12,
				HeightRequest = 18,
				VerticalTextAlignment = TextAlignment.Center,
				HorizontalOptions = LayoutOptions.Center,
				VerticalOptions = LayoutOptions.Center,
				TextColor = coral ? Res("OnBrand") : Res("InkPrimary")
			}
		};
		Button tap = new Button { BackgroundColor = Colors.Transparent, BorderWidth = 0 };
		tap.Clicked += clicked;
		Grid.SetColumn(pill, column);
		Grid.SetColumn(tap, column);
		grid.Children.Add(pill);
		grid.Children.Add(tap);
	}

	// Copies what was typed into the working copy (before the editor is rebuilt)
	private void ReadDraftEntries()
	{
		if (draftNameEntry != null)
			draftName = draftNameEntry.Text ?? "";
		for (int i = 0; i < draftChoices.Count && i < draftLabelEntries.Count; i++)
		{
			draftChoices[i].Label = draftLabelEntries[i].Text ?? "";
			draftChoices[i].PriceDelta = ParsePrice(draftPriceEntries[i].Text);
		}
	}

	private void OnModeClicked(object sender, EventArgs e)
	{
		ReadDraftEntries();
		draftMode = (string)((Button)sender).CommandParameter;
		BuildGroups();
	}

	private void OnDefaultClicked(object sender, EventArgs e)
	{
		ReadDraftEntries();
		int index = (int)((Button)sender).CommandParameter;
		for (int i = 0; i < draftChoices.Count; i++)
			draftChoices[i].IsDefault = i == index;
		BuildGroups();
	}

	private void OnRemoveChoiceClicked(object sender, EventArgs e)
	{
		ReadDraftEntries();
		int index = (int)((ImageButton)sender).CommandParameter;
		if (index < draftChoices.Count)
			draftChoices.RemoveAt(index);
		BuildGroups();
	}

	private void OnAddChoiceClicked(object sender, EventArgs e)
	{
		ReadDraftEntries();
		draftChoices.Add(new MenuOptionChoices());
		BuildGroups();
	}

	private void OnEditorCancelClicked(object sender, EventArgs e)
	{
		editIndex = -1;
		BuildGroups();
	}

	private async void OnEditorDoneClicked(object sender, EventArgs e)
	{
		try
		{
			ApplyDraft();
			BuildGroups();
		}
		catch (Exception ex)
		{
			await DisplayAlertAsync("Option Group", ex.Message, "OK");
		}
	}

	/// <summary>Validates the editor and writes it into groups (a new group gets the default settings).</summary>
	private void ApplyDraft()
	{
		// Validate raw price text before overwriting so negative/invalid deltas aren't silently turned into ₱0
		for (int i = 0; i < draftChoices.Count && i < draftPriceEntries.Count; i++)
		{
			string rawLabel = InputGuard.SanitizeText(i < draftLabelEntries.Count ? draftLabelEntries[i].Text : "", InputGuard.MaxChoiceLabelLength);
			string rawPrice = (draftPriceEntries[i].Text ?? "").Trim();
			if (rawLabel != "" && rawPrice != "")
			{
				if (!InputGuard.TryParseMoney(rawPrice, 0m, InputGuard.MaxUnitPrice, out _))
					throw new InvalidOperationException($"Option price for \"{rawLabel}\" must be between ₱0.00 and ₱{InputGuard.MaxUnitPrice:N2}.");
			}
		}

		ReadDraftEntries();
		string name = InputGuard.SanitizeText(draftName, InputGuard.MaxGroupNameLength);
		if (name == "")
			throw new InvalidOperationException("Enter a valid option group name.");
		var choices = draftChoices
			.Select(c => new MenuOptionChoices
			{
				Label = InputGuard.SanitizeText(c.Label, InputGuard.MaxChoiceLabelLength),
				PriceDelta = Math.Max(0m, c.PriceDelta),
				IsDefault = c.IsDefault
			})
			.Where(c => c.Label != "")
			.ToList();
		if (choices.Count == 0)
			throw new InvalidOperationException("Add at least one valid choice.");

		ProductGroupEdit edit;
		if (editIndex < groups.Count)
		{
			edit = groups[editIndex];
		}
		else
		{
			edit = new ProductGroupEdit();
			edit.Group.IconKey = "Extras";
			edit.Group.IconCoral = false;
			edit.Group.AccentMode = "Never";
			groups.Add(edit);
		}
		edit.Group.Name = name;
		edit.Group.SelectionMode = draftMode;
		edit.Group.IsRequired = draftMode == "single";

		// Keep Summary / CartLabel / IsAvailable of choices that already existed (matched by label)
		var newChoices = new List<MenuOptionChoices>();
		foreach (var c in choices)
		{
			var old = edit.Choices.FirstOrDefault(x => x.Label == c.Label);
			newChoices.Add(new MenuOptionChoices
			{
				Label = c.Label,
				PriceDelta = c.PriceDelta,
				IsDefault = draftMode == "single" && c.IsDefault,
				Summary = old == null ? "" : old.Summary,
				CartLabel = old == null ? "" : old.CartLabel,
				IsAvailable = old == null || old.IsAvailable
			});
		}
		edit.Choices = newChoices;
		FixDefaults(edit);
		editIndex = -1;
	}

	// A single group has exactly one default (the first if none is marked); multi groups keep theirs
	private static void FixDefaults(ProductGroupEdit edit)
	{
		if (edit.Group.SelectionMode != "single" || edit.Choices.Count == 0)
			return;
		int first = edit.Choices.FindIndex(c => c.IsDefault);
		if (first < 0)
			first = 0;
		for (int i = 0; i < edit.Choices.Count; i++)
			edit.Choices[i].IsDefault = i == first;
	}

	private Color Res(string key)
	{
		if (Resources.TryGetValue(key, out object value))
			return (Color)value;
		return (Color)Application.Current!.Resources[key];
	}

#if DEBUG
	// Design comparison only (DebugScreens): put the page in the given state.
	public Task DebugShow(string state)
	{
		return Task.CompletedTask;
	}
#endif
}
