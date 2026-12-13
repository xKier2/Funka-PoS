using System.Globalization;
using System.Text.RegularExpressions;
using Funka.Data;
using Funka.Services;

namespace Funka.Pages;

public partial class AdminCashiersPage : ContentPage
{

	const double KnobTravel = 18;

	const double CardRowHeight = 140;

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

		await ShowStaff();
	}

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

	private string Initials(string fullName)
	{
		return InputGuard.SafeInitials(fullName);
	}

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

	private async void OnAddStaffClicked(object sender, EventArgs e)
	{
		await OpenPopup(null, true);
	}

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

		popupLayer.Opacity = animate ? 0 : 1;
		popupLayer.IsVisible = true;
		if (animate)
			await popupLayer.FadeTo(1, Motion.Dissolve, Motion.InOut);
	}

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

	private async void OnSaveClicked(object sender, EventArgs e)
	{
		if (!saveButton.IsEnabled)
			return;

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
			System.Diagnostics.Debug.WriteLine($"[AdminCashiersPage.OnConfirmSignOutClicked] {ex}");
			await DisplayAlertAsync("Sign Out", "Could not complete sign-out.", "OK");
		}
	}

#if DEBUG

	public async Task DebugShow(string state)
	{
		if (state == "add")
			await OpenPopup(null, false);

		if (state == "signout")
			await ShowSignOut(false);

		searchEntry.Unfocus();
		signOutCancelButton.Unfocus();
	}
#endif
}

public class StaffCard
{
	public Employees Employee { get; set; } = new Employees();
	public string Name { get; set; } = "";
	public string Code { get; set; } = "";
	public string Initials { get; set; } = "";
	public string LastSignIn { get; set; } = "";
	public Color AvatarColor { get; set; } = Colors.Transparent;
	public Color InitialsColor { get; set; } = Colors.Transparent;
	public Color NameColor { get; set; } = Colors.Transparent;
	public Color TrackColor { get; set; } = Colors.Transparent;
	public double KnobX { get; set; }
	public string BadgeText { get; set; } = "";
	public Color BadgeColor { get; set; } = Colors.Transparent;
	public Color BadgeBackground { get; set; } = Colors.Transparent;
}
