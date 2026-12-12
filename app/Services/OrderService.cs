using Funka.Data;
using Funka.Models;

namespace Funka.Services;

public enum OrderType { DineIn, Takeout }
public enum PaymentMethod { QRPh, Cash }

/// <summary>The order being rung up right now. One instance lives at App.Order.
/// The cart itself is stored in SQLite (ActiveCartItems); this class keeps a copy for the screens
/// plus the choices that are only saved at checkout (order type, payment, reference).</summary>
public class OrderService
{
    public List<ActiveCartItems> Cart { get; set; } = new List<ActiveCartItems>();
    public string OrderId { get; set; } = "#FNK-0001"; // number the next checkout will get
    public decimal VatRate { get; set; } = 0.12m;

    public OrderType Type { get; set; } = OrderType.DineIn;
    public PaymentMethod Payment { get; set; } = PaymentMethod.QRPh;
    public string Reference { get; set; } = "";
    public decimal AmountTendered { get; set; }   // cash only; 0 = exact
    public int LastSavedOrderId { get; set; }     // Orders.Id of the last checkout, for the receipt page

    // Receipt page: which order to show, and whether it was opened from Order History
    // (then it shows only "Share Receipt" and Back returns to the history list).
    public int ReceiptOrderId { get; set; }
    public bool ReceiptFromHistory { get; set; }

    // Signed-in staff (Login screen) and when their shift started (Settings "Shift started").
    public Employees? CurrentEmployee { get; set; }
    public DateTime ShiftStartedAt { get; set; } = DateTime.Now;

    // Settings the order screens follow (loaded by Refresh()).
    public string DefaultOrderType { get; set; } = "Dine-In";
    public bool AutoOpenReceipt { get; set; }

    public int ItemCount => Cart.Sum(c => c.Quantity);
    public decimal Total => Cart.Sum(c => c.LineTotal);
    /// <summary>Prices include VAT.</summary>
    public decimal Vat => Math.Round(Total * VatRate / (1 + VatRate), 2);

    /// <summary>Reloads the cart, next order number and VAT rate from the database.</summary>
    public async Task Refresh()
    {
        Cart = await App.Db.GetCart();
        OrderId = await App.Db.PeekNextOrderNumber();
        var settings = await App.Db.GetSettings();
        if (settings != null)
        {
            VatRate = settings.VatRate;
            DefaultOrderType = settings.DefaultOrderType;
            AutoOpenReceipt = settings.AutoOpenReceipt;
        }
    }

    /// <summary>Staff Drawer "Sign Out": forgets who is signed in and empties the unsaved cart,
    /// so the next cashier starts fresh. Saved orders stay in the database.</summary>
    public async Task SignOut()
    {
        CurrentEmployee = null;
        await App.Db.ClearCart();
        await Refresh();
        ResetForNewOrder();
    }

    /// <summary>Signs a staff member in. Returns false if the ID or password is wrong.</summary>
    public async Task<bool> SignIn(string employeeCode, string password)
    {
        var employee = await App.Db.SignIn(employeeCode, password);
        if (employee == null)
            return false;

        // Isolate sessions: clear any orphaned unsaved cart rows from a previous unclosed shift
        if (CurrentEmployee == null || CurrentEmployee.Id != employee.Id)
            await App.Db.ClearCart();

        CurrentEmployee = employee;
        ShiftStartedAt = DateTime.Now;
        await Refresh();
        ResetForNewOrder();
        return true;
    }

    public async Task Add(Dish dish, int[] selected, int quantity)
    {
        await App.Db.AddToCart(dish, selected, quantity);
        await Refresh();
    }

    public async Task Remove(ActiveCartItems item)
    {
        await App.Db.RemoveFromCart(item);
        await Refresh();
    }

    /// <summary>Saves the cart as a paid order (one transaction). Returns the order, or null (see App.Db.StatusMessage).</summary>
    public async Task<Orders?> Checkout()
    {
        string type = Type == OrderType.DineIn ? "Dine-In" : "Takeout";
        string method = Payment == PaymentMethod.QRPh ? "QRPh" : "Cash";

        var order = await App.Db.Checkout(type, method, Reference, AmountTendered);
        if (order != null)
        {
            LastSavedOrderId = order.Id;
            ReceiptOrderId = order.Id;
            ReceiptFromHistory = false;
            await Refresh();
        }
        return order;
    }

    /// <summary>Resets the per-order choices for the next customer ("New Order").</summary>
    public void ResetForNewOrder()
    {
        Type = DefaultOrderType == "Takeout" ? OrderType.Takeout : OrderType.DineIn; // Settings "Default Order Type"
        Payment = PaymentMethod.QRPh;
        Reference = "";
        AmountTendered = 0;
    }
}
