using System.Text.RegularExpressions;
using Funka.Services;

namespace Funka.Pages;

public partial class LoginPage : ContentPage
{
	private const int MaxFailedAttempts = 5;
	private static readonly TimeSpan LockoutDuration = TimeSpan.FromSeconds(30);

	private int failedAttempts;
	private DateTime? lockedUntilUtc;

	public LoginPage()
	{
		InitializeComponent();
	}

	private async void OnNavigatedTo(object sender, NavigatedToEventArgs e)
	{
		PasswordEntry.Text = "";
		LoginCard.Opacity = 0;
		await LoginCard.FadeToAsync(1, Motion.Dissolve);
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
			IdEntry.Text = digitsOnly;
			IdEntry.CursorPosition = digitsOnly.Length;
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

		if (lockedUntilUtc.HasValue)
		{
			TimeSpan remaining = lockedUntilUtc.Value - DateTime.UtcNow;
			if (remaining > TimeSpan.Zero)
			{
				int secs = Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds));
				await DisplayAlertAsync("Too many attempts", $"Sign-in is temporarily locked. Try again in {secs}s.", "OK");
				return;
			}
			lockedUntilUtc = null;
			failedAttempts = 0;
		}

		string employeeId = (IdEntry.Text ?? "").Trim();
		string password = (PasswordEntry.Text ?? "").Trim();

		if (employeeId == "")
		{
			await DisplayAlertAsync("Sign in failed", "Enter your employee ID.", "OK");
			IdEntry.Focus();
			return;
		}
		if (employeeId.Length > InputGuard.MaxEmployeeIdLength || !Regex.IsMatch(employeeId, @"^[0-9]+$"))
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
		if (password.Length > InputGuard.MaxPasswordLength || !Regex.IsMatch(password, @"^[0-9]+$"))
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
				failedAttempts = 0;
				lockedUntilUtc = null;

				string start = App.Order.CurrentEmployee?.Role == "Admin" ? "//admin-products" : "//home";
				await Shell.Current.GoToAsync(start, false);
			}
			else
			{
				failedAttempts++;
				PasswordEntry.Text = "";
				if (failedAttempts >= MaxFailedAttempts)
				{
					lockedUntilUtc = DateTime.UtcNow.Add(LockoutDuration);
					await DisplayAlertAsync("Too many attempts",
						$"5 failed sign-in attempts. Please wait {(int)LockoutDuration.TotalSeconds} seconds before trying again.", "OK");
				}
				else
				{
					await DisplayAlertAsync("Sign in failed", "Check your employee ID and password.", "OK");
					PasswordEntry.Focus();
				}
			}
		}
		catch (Exception ex)
		{
			System.Diagnostics.Debug.WriteLine($"[LoginPage] Sign-in error: {ex}");
			await DisplayAlertAsync("Sign in failed", "Unable to sign in right now. Please try again.", "OK");
		}
		finally
		{
			LoginButton.IsEnabled = true;
			LoginLabel.Text = "Login";
		}
	}
}
