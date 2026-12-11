#if DEBUG
using Funka.Pages;

namespace Funka;

/// <summary>DEBUG builds only: opens the app straight at one screen so it can be captured and
/// compared with the Figma frame (see design/compare). Not part of the real app.
/// Set the environment variable FUNKA_SCREEN before starting the exe:
///   home, home:Mains (category), sheet:Hot Pot (dish sheet), active (Home with the cart bar),
///   confirm, confirm:cash, confirm:qr, confirm:success, receipt
/// FUNKA_DB can point at a separate database file so several copies can run at once.</summary>
public static class DebugScreens
{
    public static string? DatabasePath => Environment.GetEnvironmentVariable("FUNKA_DB");

    public static async Task Open()
    {
        string? screen = Environment.GetEnvironmentVariable("FUNKA_SCREEN");
        if (string.IsNullOrEmpty(screen))
            return;

        string[] parts = screen.Split(':', 2);
        string name = parts[0];
        string state = parts.Length > 1 ? parts[1] : "";

        await Task.Delay(500);

        // Same order as the Figma frames: #FNK-0042 with Hot Pot (defaults) and Milk Tea (Large, 50%, Pearls)
        if (name != "home" && name != "sheet")
        {
            await App.Db.DebugReset(41);
            var menu = await App.Db.GetMenu("", "");
            var hotPot = menu.First(d => d.Name == "Hot Pot");
            var milkTea = menu.First(d => d.Name == "Milk Tea");
            await App.Db.AddToCart(hotPot, hotPot.Options.Select(g => g.DefaultIndex).ToArray(), 1);
            await App.Db.AddToCart(milkTea, new[] { 1, 2, 0 }, 1);
            await App.Order.Refresh();
        }

        if (name == "home" || name == "sheet" || name == "active")
        {
            if (Shell.Current.CurrentPage is HomePage home)
                await home.DebugShow(name == "sheet" ? "sheet:" + state : state);
        }
        else if (name == "confirm")
        {
            await Shell.Current.GoToAsync("confirm", false);
            await Task.Delay(500);
            if (Shell.Current.CurrentPage is ConfirmOrderPage confirm)
                await confirm.DebugShow(state);
        }
        else if (name == "receipt")
        {
            await App.Order.Checkout();
            await Shell.Current.GoToAsync("receipt", false);
        }
    }
}
#endif
