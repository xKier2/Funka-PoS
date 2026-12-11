#if DEBUG
using Funka.Pages;
using Funka.Services;

namespace Funka;

/// <summary>DEBUG builds only: opens the app straight at one screen so it can be captured and
/// compared with the Figma frame (see design/compare). Not part of the real app.
/// Set the environment variable FUNKA_SCREEN before starting the exe:
///   login, home, home:Mains (category), sheet:Hot Pot (dish sheet), active (Home with the cart bar),
///   confirm, confirm:cash, confirm:qr, confirm:success, receipt,
///   history, history:Cash / history:QRPh (filter chip), receipt:history, settings
/// FUNKA_DB can point at a separate database file so several copies can run at once.</summary>
public static class DebugScreens
{
    public static string? DatabasePath => Environment.GetEnvironmentVariable("FUNKA_DB");

    public static async Task Open()
    {
        string? screen = Environment.GetEnvironmentVariable("FUNKA_SCREEN");
        if (string.IsNullOrEmpty(screen) || screen == "login")
            return; // the app already opens on Login

        string[] parts = screen.Split(':', 2);
        string name = parts[0];
        string state = parts.Length > 1 ? parts[1] : "";

        await Task.Delay(500);

        if (name.StartsWith("admin-") || name.StartsWith("product-"))
        {
            await OpenAdmin(name, state);
            return;
        }

        // Sign in with the seeded account, as the real flow would
        await App.Order.SignIn(Data.FunkaDatabase.SeedEmployeeCode, Data.FunkaDatabase.SeedEmployeePassword);
        App.Order.ShiftStartedAt = DateTime.Today.AddHours(8); // Figma: "Shift started 8:00 AM"

        if (name == "history" || name == "settings" || (name == "receipt" && state == "history"))
        {
            await SeedHistory();
        }
        else if (name != "home" && name != "sheet")
        {
            // Same order as the Figma frames: #FNK-0042 with Hot Pot (defaults) and Milk Tea (Large, 50%, Pearls)
            await App.Db.DebugReset(41);
            await AddToCart("Hot Pot", null);
            await AddToCart("Milk Tea", new[] { 1, 2, 0 });
            await App.Order.Refresh();
        }

        if (name == "home" || name == "sheet" || name == "active")
        {
            // Staff Drawer frame (home:drawer, home:signout): Xiao Long Bao is sold out
            if (state == "drawer" || state == "signout")
                foreach (var p in await App.Db.GetAdminProducts())
                    await App.Db.SetProductAvailable(p.Id, p.Name != "Xiao Long Bao");
            await Shell.Current.GoToAsync("//home", false);
            await Task.Delay(500);
            if (Shell.Current.CurrentPage is HomePage home)
                await home.DebugShow(name == "sheet" ? "sheet:" + state : state);
        }
        else if (name == "confirm")
        {
            await Shell.Current.GoToAsync("//home", false);
            await Shell.Current.GoToAsync("confirm", false);
            await Task.Delay(500);
            if (Shell.Current.CurrentPage is ConfirmOrderPage confirm)
                await confirm.DebugShow(state);
        }
        else if (name == "receipt" && state == "history")
        {
            // Opened from Order History: the newest order (#FNK-0042)
            await Shell.Current.GoToAsync("//history", false);
            var orders = await App.Db.GetOrders("All", "");
            App.Order.ReceiptOrderId = orders[0].Id;
            App.Order.ReceiptFromHistory = true;
            await Shell.Current.GoToAsync("receipt", false);
        }
        else if (name == "receipt")
        {
            await Shell.Current.GoToAsync("//home", false);
            await App.Order.Checkout();
            await Shell.Current.GoToAsync("receipt", false);
        }
        else if (name == "history")
        {
            await Shell.Current.GoToAsync("//history", false);
            await Task.Delay(500);
            if (state != "" && Shell.Current.CurrentPage is OrderHistoryPage history)
                await history.DebugShow(state);
        }
        else if (name == "settings")
        {
            await Shell.Current.GoToAsync("//settings", false);
        }
    }

    /// <summary>Admin panel screens: admin-products, product-edit:Hot Pot, product-add, admin-revenue,
    /// admin-revenue:week / :month, admin-cashiers, admin-cashiers:add (the Add Cashier popup).</summary>
    private static async Task OpenAdmin(string name, string state)
    {
        await App.Order.SignIn(Data.FunkaDatabase.SeedAdminCode, Data.FunkaDatabase.SeedAdminPassword);

        // Seed the orders first: the seeding adds dishes to the cart, which needs them available
        if (name == "admin-revenue")
            await SeedHistory();

        // Figma Products frame: Xiao Long Bao is sold out (7 available, 1 sold out)
        foreach (var p in await App.Db.GetAdminProducts())
            await App.Db.SetProductAvailable(p.Id, p.Name != "Xiao Long Bao");

        if (name == "admin-products")
        {
            await Shell.Current.GoToAsync("//admin-products", false);
            await ShowState(state);
        }
        else if (name == "product-edit" || name == "product-add")
        {
            await Shell.Current.GoToAsync("//admin-products", false);
            var products = await App.Db.GetAdminProducts();
            ProductEditorPage.ProductId = name == "product-add" ? 0 : products.First(p => p.Name == state).Id;
            await Shell.Current.GoToAsync("product-editor", false);
        }
        else if (name == "admin-revenue")
        {
            await Shell.Current.GoToAsync("//admin-revenue", false);
            await ShowState(state);
        }
        else if (name == "admin-cashiers")
        {
            // The four accounts in the Figma Cashiers frame. Figma gives the last two the same ID (EMP-0106),
            // which the database refuses, so the fourth is EMP-0107 here.
            string pw = "debug-pass-01";
            await App.Db.AddCashier("EMP-0105", "Michael Lewis Moreno", pw);
            await App.Db.AddCashier("EMP-0106", "Lhil Kevin Nash C. Mendoza", pw);
            await App.Db.AddCashier("EMP-0107", "Loraynejazs C. Gutierrez", pw);
            await App.Db.DebugSetStaff("EMP-0104", "Kier Gabriel Tongol", DateTime.Today.AddHours(8));
            await App.Db.DebugSetStaff("EMP-0105", "Michael Lewis Moreno", DateTime.Today.AddDays(-1).AddHours(18).AddMinutes(15));
            await App.Db.DebugSetStaff("EMP-0106", "Lhil Kevin Nash C. Mendoza", DateTime.Today.AddDays(-9).AddHours(17).AddMinutes(40));
            await App.Db.DebugSetStaff("EMP-0107", "Loraynejazs C. Gutierrez", DateTime.Today.AddDays(-9).AddHours(17).AddMinutes(40));
            foreach (var e in await App.Db.GetStaff(""))
                await App.Db.SetEmployeeActive(e.Id, e.EmployeeCode == "EMP-0104" || e.EmployeeCode == "EMP-0105");
            await Shell.Current.GoToAsync("//admin-cashiers", false);
            await ShowState(state);
        }
    }

    private static async Task ShowState(string state)
    {
        await Task.Delay(500);
        if (state == "")
            return;
        if (Shell.Current.CurrentPage is AdminProductsPage products)
            await products.DebugShow(state);
        else if (Shell.Current.CurrentPage is AdminRevenuePage revenue)
            await revenue.DebugShow(state);
        else if (Shell.Current.CurrentPage is AdminCashiersPage cashiers)
            await cashiers.DebugShow(state);
    }

    private static async Task AddToCart(string dishName, int[]? selected)
    {
        var menu = await App.Db.GetMenu("", "");
        var dish = menu.First(d => d.Name == dishName);
        await App.Db.AddToCart(dish, selected ?? dish.Options.Select(g => g.DefaultIndex).ToArray(), 1);
    }

    /// <summary>The four orders in the Figma "Order History" frame (#FNK-0039 to #FNK-0042, today).</summary>
    private static async Task SeedHistory()
    {
        await App.Db.DebugReset(38);
        await SaveOrder(OrderType.DineIn, PaymentMethod.Cash, 12, 40, new[] { "Tang Yuan", "Milk Tea" });
        await SaveOrder(OrderType.DineIn, PaymentMethod.QRPh, 13, 18, new[] { "Char Siu" });
        await SaveOrder(OrderType.Takeout, PaymentMethod.Cash, 13, 52, new[] { "Peking Duck", "Xiao Long Bao", "Dumplings", "Soft Drinks" });
        await AddToCart("Hot Pot", null);
        await AddToCart("Milk Tea", new[] { 1, 2, 0 });
        await App.Order.Refresh();
        await SaveOrderFromCart(OrderType.DineIn, PaymentMethod.QRPh, 14, 35);
        App.Order.ResetForNewOrder();
    }

    private static async Task SaveOrder(OrderType type, PaymentMethod payment, int hour, int minute, string[] dishes)
    {
        foreach (string dish in dishes)
            await AddToCart(dish, null);
        await App.Order.Refresh();
        await SaveOrderFromCart(type, payment, hour, minute);
    }

    private static async Task SaveOrderFromCart(OrderType type, PaymentMethod payment, int hour, int minute)
    {
        App.Order.Type = type;
        App.Order.Payment = payment;
        App.Order.Reference = "";
        App.Order.AmountTendered = 0;
        var order = await App.Order.Checkout();
        if (order != null)
            await App.Db.DebugSetOrderTime(order.Id, DateTime.Today.AddHours(hour).AddMinutes(minute));
    }
}
#endif
