using System.Text.RegularExpressions;

namespace Funka.Pages;

public partial class LoginPage : ContentPage
{
	public LoginPage()
	{
		InitializeComponent();
	}

	private void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		PasswordEntry.Text = "";
	}

	private void OnIdTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.NewTextValue))
			return;
		string digitsOnly = Regex.Replace(e.NewTextValue, @"[^0-9]", "");
		if (digitsOnly != e.NewTextValue)
		{
			IdEntry.Text = digitsOnly;
			IdEntry.CursorPosition = digitsOnly.Length;
		}
	}

	private void OnPasswordTextChanged(object? sender, TextChangedEventArgs e)
	{
		if (string.IsNullOrEmpty(e.NewTextValue))
			return;
		string digitsOnly = Regex.Replace(e.NewTextValue, @"[^0-9]", "");
		if (digitsOnly != e.NewTextValue)
		{
			PasswordEntry.Text = digitsOnly;
			PasswordEntry.CursorPosition = digitsOnly.Length;
		}
	}

	private void OnIdCompleted(object sender, EventArgs e)
	{
		PasswordEntry.Focus();
	}

	private void OnPasswordCompleted(object sender, EventArgs e)
	{
		OnLoginClicked(sender, e);
	}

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
			return;

		if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
		{
			await DisplayAlertAsync("No Internet", "An internet connection is required to sign in.", "OK");
			return;
		}

		string employeeId = (IdEntry.Text ?? "").Trim();
		string password = (PasswordEntry.Text ?? "").Trim();

		if (employeeId == "")
		{
			await DisplayAlertAsync("Sign in failed", "Enter your employee ID.", "OK");
			IdEntry.Focus();
			return;
		}
		if (!Regex.IsMatch(employeeId, @"^[0-9]+$"))
		{
			await DisplayAlertAsync("Sign in failed", "Employee ID must contain numbers only.", "OK");
			IdEntry.Focus();
			return;
		}
		if (password == "")
		{
			await DisplayAlertAsync("Sign in failed", "Enter your password.", "OK");
			PasswordEntry.Focus();
			return;
		}
		if (!Regex.IsMatch(password, @"^[0-9]+$"))
		{
			await DisplayAlertAsync("Sign in failed", "Password must contain numbers only.", "OK");
			PasswordEntry.Focus();
			return;
		}

		LoginButton.IsEnabled = false;
		LoginLabel.Text = "Signing in…";
		try
		{
			bool ok = await App.Order.SignIn(employeeId, password);
			if (ok)
			{
				await Shell.Current.GoToAsync("//home", false);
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

