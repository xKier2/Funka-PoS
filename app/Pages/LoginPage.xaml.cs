namespace Funka.Pages;

public partial class LoginPage : ContentPage
{
	public LoginPage()
	{
		InitializeComponent();
	}

	// Each time Login is shown: clear the password and fade the card in.
	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		PasswordEntry.Text = "";
		LoginCard.Opacity = 0;
		await LoginCard.FadeTo(1, Motion.Dissolve);
	}

	// Enter in the ID field moves to the password field.
	private void OnIdCompleted(object sender, EventArgs e)
	{
		PasswordEntry.Focus();
	}

	// Enter in the password field signs in.
	private void OnPasswordCompleted(object sender, EventArgs e)
	{
		OnLoginClicked(sender, e);
	}

	// Eye: show or hide the password.
	private void OnEyeClicked(object sender, EventArgs e)
	{
		PasswordEntry.IsPassword = !PasswordEntry.IsPassword;
		if (PasswordEntry.IsPassword)
			EyeIcon.Source = "ic_eye_muted.png";
		else
			EyeIcon.Source = "ic_eye_ink.png";
	}

	private async void OnLoginClicked(object sender, EventArgs e)
	{
		if (!LoginButton.IsEnabled)
			return; // already signing in

		string employeeId = (IdEntry.Text ?? "").Trim();
		string password = PasswordEntry.Text ?? "";

		try
		{
			if (employeeId == "")
				throw new Exception("Enter your employee ID.");
			if (password == "")
				throw new Exception("Enter your password.");
		}
		catch (Exception ex)
		{
			await DisplayAlertAsync("Sign in failed", ex.Message, "OK");
			if (employeeId == "")
				IdEntry.Focus();
			else
				PasswordEntry.Focus();
			return;
		}

		// Hashing the password takes a moment: block a second tap meanwhile.
		LoginButton.IsEnabled = false;
		LoginLabel.Text = "Signing in…";
		try
		{
			bool ok = await App.Order.SignIn(employeeId, password);
			if (ok)
			{
				// Admins open the admin panel; cashiers open the menu
				string start = App.Order.CurrentEmployee?.Role == "Admin" ? "//admin-products" : "//home";
				await Shell.Current.GoToAsync(start, false);
			}
			else
			{
				await DisplayAlertAsync("Sign in failed", "Check your employee ID and password.", "OK");
				PasswordEntry.Text = "";
				PasswordEntry.Focus();
			}
		}
		catch (Exception ex)
		{
			await DisplayAlertAsync("Sign in failed", ex.Message, "OK");
		}
		finally
		{
			LoginButton.IsEnabled = true;
			LoginLabel.Text = "Login";
		}
	}
}
