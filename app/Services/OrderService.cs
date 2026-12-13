using Funka.Data;
using Funka.Models;

namespace Funka.Services;

public enum OrderType { DineIn, Takeout }
public enum PaymentMethod { QRPh, Cash }

public class OrderService
{
    public List<ActiveCartItems> Cart { get; set; } = new List<ActiveCartItems>();
    public string OrderId { get; set; } = "#FNK-0001";
    public decimal VatRate { get; set; } = 0.12m;

    public OrderType Type { get; set; } = OrderType.DineIn;
    public PaymentMethod Payment { get; set; } = PaymentMethod.QRPh;
    public string Reference { get; set; } = "";
    public decimal AmountTendered { get; set; }
    public int LastSavedOrderId { get; set; }

    public int ReceiptOrderId { get; set; }
    public bool ReceiptFromHistory { get; set; }

    public Employees? CurrentEmployee { get; set; }
    public DateTime ShiftStartedAt { get; set; } = DateTime.Now;

    public string DefaultOrderType { get; set; } = "Dine-In";
    public bool AutoOpenReceipt { get; set; }

    public int ItemCount => Cart.Sum(c => c.Quantity);
    public decimal Total => Cart.Sum(c => c.LineTotal);

    public decimal Vat => Math.Round(Total * VatRate / (1 + VatRate), 2);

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

    public async Task SignOut()
    {
        CurrentEmployee = null;
        await App.Db.ClearCart();
        await Refresh();
        ResetForNewOrder();
    }

    public async Task<bool> SignIn(string employeeCode, string password)
    {
        var employee = await App.Db.SignIn(employeeCode, password);
        if (employee == null)
            return false;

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

    public void ResetForNewOrder()
    {
        Type = DefaultOrderType == "Takeout" ? OrderType.Takeout : OrderType.DineIn;
        Payment = PaymentMethod.QRPh;
        Reference = "";
        AmountTendered = 0;
    }
}

