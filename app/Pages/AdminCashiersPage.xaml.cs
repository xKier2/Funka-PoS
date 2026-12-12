using System.Globalization;
using System.Text.RegularExpressions;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class AdminCashiersPage : ContentPage
{
	// Distance the toggle knob travels: track 40 - padding 3 x 2 - knob 16
	const double KnobTravel = 18;

	// One card: 128 high + the 12 gap each item carries as bottom padding
	const double CardRowHeight = 140;

	// The account whose password the popup resets; null while the popup adds a cashier
	Employees? resetTarget;

	public AdminCashiersPage()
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
		// Accounts may have changed (sign-ins) since the page was last shown
		await ShowStaff();
	}

	// Reads the cashier accounts from SQLite and fills the stat cards and the list
	private async Task ShowStaff()
	{
		List<Employees> all = await App.Db.GetStaff("");
		int active = all.Count(s => s.IsActive);
		activeCountLabel.Text = active.ToString();
		totalCountLabel.Text = all.Count.ToString();
		disabledCountLabel.Text = (all.Count - active).ToString();

		string search = searchEntry.Text ?? "";
		List<Employees> staff = await App.Db.GetStaff(search);

		List<StaffCard> cards = new List<StaffCard>();
		foreach (Employees employee in staff)
			cards.Add(MakeCard(employee));

		staffList.ItemsSource = cards;
		staffList.HeightRequest = cards.Count * CardRowHeight;
		accountCountLabel.Text = cards.Count == 1 ? "1 account" : $"{cards.Count} accounts";
		emptyLabel.Text = search.Trim() != "" ? "No accounts match your search" : "No cashier accounts yet";
		emptyLabel.IsVisible = cards.Count == 0;
	}

	// Turns one Employees row into what one card shows. Disabled accounts are greyed out.
	private StaffCard MakeCard(Employees employee)
	{
		bool on = employee.IsActive;

		StaffCard card = new StaffCard();
		card.Employee = employee;
		card.Name = employee.FullName;
		card.Code = employee.EmployeeCode;
		card.Initials = Initials(employee.FullName);
		card.LastSignIn = "Last sign-in: " + SignInText(employee.LastSignInAt);
		card.AvatarColor = Res(on ? "CoralSoft" : "BgSubtle");
		card.InitialsColor = Res(on ? "Coral" : "InkMuted");
		card.NameColor = Res(on ? "InkPrimary" : "InkMuted");
		card.TrackColor = Res(on ? "Success" : "BorderStrong");
		card.KnobX = on ? KnobTravel : 0;
		card.BadgeText = on ? "Active" : "Disabled";
		card.BadgeColor = Res(on ? "Success" : "InkMuted");
		card.BadgeBackground = Res(on ? "SuccessSoft" : "BgSubtle");
		return card;
	}

	// First letters of the first two name words, skipping middle initials like "C."
	// ("Kier Gabriel Tongol" = KG, "Loraynejazs C. Gutierrez" = LG, as in the design)
	private string Initials(string fullName)
	{
		return InputGuard.SafeInitials(fullName);
	}

	// "Today, 8:00 AM", "Dec 10, 6:15 PM" or "Never"
	private string SignInText(string lastSignInAt)
	{
		if (string.IsNullOrWhiteSpace(lastSignInAt))
			return "Never";
		if (!DateTime.TryParse(lastSignInAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime at)
			&& !DateTime.TryParse(lastSignInAt, CultureInfo.CurrentCulture, DateTimeStyles.None, out at))
			return "Never";
		string time = at.ToString("h:mm tt", CultureInfo.InvariantCulture);
		if (at.Date == DateTime.Today)
			return "Today, " + time;
		return at.ToString("MMM dd", CultureInfo.InvariantCulture) + ", " + time;
	}

	private async void OnSearchChanged(object sender, TextChangedEventArgs e)
	{
		await ShowStaff();
	}

	// Active / Disabled toggle: saves at once. A disabled account can't sign in.
	private async void OnToggleClicked(object sender, EventArgs e)
	{
		StaffCard card = (StaffCard)((Button)sender).CommandParameter;
		try
		{
			await App.Db.SetEmployeeActive(card.Employee.Id, !card.Employee.IsActive);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[AdminCashiersPage.OnToggleClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not update the account status.", "OK");
		}
		await ShowStaff();
	}

	// Remove cashier button: confirms, then deletes the account from SQLite.
	private async void OnRemoveClicked(object? sender, EventArgs e)
	{
		if (sender is not Button btn || btn.CommandParameter is not StaffCard card)
			return;

		bool confirm = await DisplayAlertAsync(
			"Remove Cashier",
			$"Remove {card.Employee.FullName} ({card.Employee.EmployeeCode})? This cannot be undone.",
			"Remove",
			"Cancel");

		if (!confirm)
			return;

		try
		{
			await App.Db.RemoveCashier(card.Employee.Id);
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[AdminCashiersPage.OnRemoveClicked] {ex}");
			await DisplayAlertAsync("Error", "Could not remove the account.", "OK");
		}
		await ShowStaff();
	}

	// ---------- Add Cashier / Reset Password popup ----------

	private async void OnAddStaffClicked(object sender, EventArgs e)
	{
		await OpenPopup(null, true);
	}

	// Reset Password (no Figma frame): the same popup with only the password field
	private async void OnResetClicked(object sender, EventArgs e)
	{
		StaffCard card = (StaffCard)((Button)sender).CommandParameter;
		await OpenPopup(card.Employee, true);
	}

	private async Task OpenPopup(Employees? employee, bool animate)
	{
		resetTarget = employee;
		bool adding = employee == null;

		idField.IsVisible = adding;
		nameField.IsVisible = adding;
		if (adding)
		{
			popupTitle.Text = "Add Cashier";
			popupSubtitle.Text = "Assign a new Employee ID & password";
			passwordLabel.Text = "Password";
			passwordEntry.Placeholder = "Password";
			saveLabel.Text = "Create Account";
		}
		else
		{
			popupTitle.Text = "Reset Password";
			popupSubtitle.Text = $"{employee!.FullName} • {employee.EmployeeCode}";
			passwordLabel.Text = "New Password";
			passwordEntry.Placeholder = "At least 6 characters";
			saveLabel.Text = "Save Password";
		}
		idEntry.Text = "";
		nameEntry.Text = "";
		passwordEntry.Text = "";

		// DISSOLVE 200ms ease-in-out (backdrop and card together)
		popupLayer.Opacity = animate ? 0 : 1;
		popupLayer.IsVisible = true;
		if (animate)
			await popupLayer.FadeTo(1, Motion.Dissolve, Motion.InOut);
	}

	// Close button, Cancel and a tap on the backdrop (prototype: CLOSE, instant)
	private void OnClosePopupClicked(object sender, EventArgs e)
	{
		ClosePopup();
	}

	private void ClosePopup()
	{
		idEntry.Unfocus();
		nameEntry.Unfocus();
		passwordEntry.Unfocus();
		popupLayer.IsVisible = false;
		resetTarget = null;
	}

	// Allow digits 0-9 only in Employee ID (blocks letters & special characters as typed/pasted).
	private void OnIdTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.NewTextValue))
			return;
		string digitsOnly = Regex.Replace(e.NewTextValue, @"[^0-9]", "");
		if (digitsOnly.Length > InputGuard.MaxEmployeeIdLength)
			digitsOnly = digitsOnly[..InputGuard.MaxEmployeeIdLength];
		if (digitsOnly != e.NewTextValue)
		{
			idEntry.Text = digitsOnly;
			idEntry.CursorPosition = digitsOnly.Length;
		}
	}

	// Allow digits 0-9 only in Password (blocks letters & special characters as typed/pasted).
	private void OnPasswordTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.NewTextValue))
			return;
		string digitsOnly = Regex.Replace(e.NewTextValue, @"[^0-9]", "");
		if (digitsOnly.Length > InputGuard.MaxPasswordLength)
			digitsOnly = digitsOnly[..InputGuard.MaxPasswordLength];
		if (digitsOnly != e.NewTextValue)
		{
			passwordEntry.Text = digitsOnly;
			passwordEntry.CursorPosition = digitsOnly.Length;
		}
	}

	// Enter moves to the next field; Enter in the password field saves
	private void OnIdCompleted(object sender, EventArgs e)
	{
		nameEntry.Focus();
	}

	private void OnNameCompleted(object sender, EventArgs e)
	{
		passwordEntry.Focus();
	}

	private void OnPasswordCompleted(object sender, EventArgs e)
	{
		OnSaveClicked(sender, e);
	}

	// Create Account / Save Password. On failure the reason is shown and the typed values stay (not the password).
	private async void OnSaveClicked(object sender, EventArgs e)
	{
		if (!saveButton.IsEnabled)
			return; // already saving (hashing the password takes a moment)

		saveButton.IsEnabled = false;
		try
		{
			string password = passwordEntry.Text ?? "";
			string error;
			if (resetTarget == null)
				error = await App.Db.AddCashier((idEntry.Text ?? "").Trim(), (nameEntry.Text ?? "").Trim(), password);
			else
				error = await App.Db.ResetPassword(resetTarget.Id, password);

			if (error != "")
				throw new Exception(error);

			string done = resetTarget == null ? "" : $"The password of {resetTarget.FullName} was changed.";
			ClosePopup();
			await ShowStaff();
			if (done != "")
				await DisplayAlertAsync("Reset Password", done, "OK");
		}
		catch (Exception ex)
		{
			string title = resetTarget == null ? "Add Cashier" : "Reset Password";
			await DisplayAlertAsync(title, ex.Message, "OK");
			passwordEntry.Text = "";
		}
		finally
		{
			saveButton.IsEnabled = true;
		}
	}

	// ---------- Bottom navbar ----------

	private async void OnTabClicked(object sender, EventArgs e)
	{
		Button button = (Button)sender;
		await Shell.Current.GoToAsync((string)button.CommandParameter, false);
	}

	private Color Res(string key)
	{
		return (Color)Application.Current!.Resources[key];
	}

	// ===== Sign Out (top bar button): the cashier side's "Sign Out - Popup" =====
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

	// Cancel and a tap on the backdrop (prototype: CLOSE, instant)
	private void OnCloseSignOutClicked(object sender, EventArgs e)
	{
		signOutLayer.IsVisible = false;
	}

	// Forget the signed-in staff and the unsaved cart, then back to the login screen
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
			System.Diagnostics.Debug.WriteLine($"[AdminCashiersPage.OnConfirmSignOutClicked] {ex}");
			await DisplayAlertAsync("Sign Out", "Could not complete sign-out.", "OK");
		}
	}

#if DEBUG
	// Design comparison only (DebugScreens): "add" opens the Add Cashier popup without the fade.
	public async Task DebugShow(string state)
	{
		if (state == "add")
			await OpenPopup(null, false);
		// "signout": the Sign Out popup, already faded in
		if (state == "signout")
			await ShowSignOut(false);
		// Without a real tap Windows hands keyboard focus to the search box; keep the capture clean
		searchEntry.Unfocus();
		signOutCancelButton.Unfocus();
	}
#endif
}

// What one staff card shows (built from an Employees row in MakeCard)
public class StaffCard
{
	public Employees Employee { get; set; } = new Employees();
	public string Name { get; set; } = "";
	public string Code { get; set; } = "";            // "EMP-0104"
	public string Initials { get; set; } = "";        // "KG"
	public string LastSignIn { get; set; } = "";      // "Last sign-in: Today, 8:00 AM"
	public Color AvatarColor { get; set; } = Colors.Transparent;
	public Color InitialsColor { get; set; } = Colors.Transparent;
	public Color NameColor { get; set; } = Colors.Transparent;
	public Color TrackColor { get; set; } = Colors.Transparent;
	public double KnobX { get; set; }
	public string BadgeText { get; set; } = "";       // "Active" / "Disabled"
	public Color BadgeColor { get; set; } = Colors.Transparent;
	public Color BadgeBackground { get; set; } = Colors.Transparent;
}
