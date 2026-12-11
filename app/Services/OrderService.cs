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
            VatRate = settings.VatRate;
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
            await Refresh();
        }
        return order;
    }

    /// <summary>Resets the per-order choices for the next customer ("New Order").</summary>
    public void ResetForNewOrder()
    {
        Type = OrderType.DineIn;
        Payment = PaymentMethod.QRPh;
        Reference = "";
        AmountTendered = 0;
    }
}
