using System.Text.Json;
using Funka.Models;

namespace Funka.Data;

public partial class FunkaDatabase
{
    public async Task<List<ActiveCartItems>> GetCart()
    {
        try
        {
            await Init();
            return await conn!.Table<ActiveCartItems>().OrderBy(c => c.Id).ToListAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read the cart. {ex.Message}";
            return new List<ActiveCartItems>();
        }
    }

    public async Task AddToCart(Dish dish, int[] selected, int quantity)
    {
        try
        {
            await Init();
            if (quantity < 1)
                throw new Exception("Quantity must be at least 1");

            var line = new CartLine(dish, selected, quantity);
            string json = JsonSerializer.Serialize(dish.Options.Select((g, i) => g.Choices[selected[i]].Id).ToList());
            var existing = await conn!.Table<ActiveCartItems>()
                .Where(c => c.MenuItemId == dish.DbId && c.SelectedOptionsJson == json)
                .FirstOrDefaultAsync();

            if (existing != null)
            {
                existing.Quantity += quantity;
                existing.LineTotal = existing.UnitPrice * existing.Quantity;
                await conn.UpdateAsync(existing);
            }
            else
            {
                await conn.InsertAsync(new ActiveCartItems
                {
                    MenuItemId = dish.DbId,
                    ItemNameSnapshot = dish.Name,
                    ImageKeySnapshot = dish.Image,
                    UnitBasePrice = dish.Price,
                    OptionsSummary = line.DescriptorText,
                    SelectedOptionsJson = json,
                    OptionsPriceDelta = line.UnitPrice - dish.Price,
                    Quantity = quantity,
                    LineTotal = line.Total,
                    AddedAt = DateTime.Now.ToString("o"),
                });
            }
            StatusMessage = $"Added {quantity} × {dish.Name}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to add {dish.Name}. {ex.Message}";
        }
    }

    public async Task RemoveFromCart(ActiveCartItems item)
    {
        try
        {
            await Init();
            await conn!.DeleteAsync(item);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to remove {item.ItemNameSnapshot}. {ex.Message}";
        }
    }

    public async Task ClearCart()
    {
        try
        {
            await Init();
            await conn!.DeleteAllAsync<ActiveCartItems>();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to clear the cart. {ex.Message}";
        }
    }

    public async Task<string> PeekNextOrderNumber()
    {
        var settings = await GetSettings();
        return $"#FNK-{(settings?.OrderSequenceCounter ?? 0) + 1:D4}";
    }

    public async Task<Orders?> Checkout(string orderType, string paymentMethod, string paymentReference, decimal amountTendered)
    {
        try
        {
            await Init();
            Orders? order = null;

            await conn!.RunInTransactionAsync(tran =>
            {
                var cart = tran.Table<ActiveCartItems>().OrderBy(c => c.Id).ToList();
                if (cart.Count == 0)
                    throw new Exception("The cart is empty.");

                var settings = tran.Get<PosSettings>(1);
                int seq = ++settings.OrderSequenceCounter;
                var now = DateTime.Now;
                decimal total = cart.Sum(c => c.LineTotal);
                decimal tendered = amountTendered > 0 ? amountTendered : total;

                string summary = string.Join(" · ", cart.Take(2).Select(c => $"{c.Quantity}× {c.ItemNameSnapshot}"));
                if (cart.Count > 2)
                    summary += $" · +{cart.Count - 2} more";

                order = new Orders
                {
                    OrderNumber = $"#FNK-{seq:D4}",
                    ReceiptCode = $"FNK{now:yyyyMMdd}{seq:D4}",
                    OrderType = orderType,
                    PaymentMethod = paymentMethod,
                    Status = "Paid",
                    ItemCount = cart.Sum(c => c.Quantity),
                    ItemsSummarySnapshot = summary,
                    Subtotal = total,
                    VatRate = settings.VatRate,
                    VatAmount = Math.Round(total * settings.VatRate / (1 + settings.VatRate), 2),
                    TotalAmount = total,
                    AmountTendered = tendered,
                    ChangeAmount = tendered - total,
                    PaymentReference = paymentReference,
                    CreatedDate = now.ToString("yyyy-MM-dd"),
                    CreatedAt = now.ToString("o"),
                };

                tran.Insert(order);
                tran.InsertAll(cart.Select(c => new OrderItems
                {
                    OrderId = order.Id,
                    MenuItemId = c.MenuItemId,
                    ItemNameSnapshot = c.ItemNameSnapshot,
                    OptionsSummarySnapshot = c.OptionsSummary,
                    SelectedOptionsJson = c.SelectedOptionsJson,
                    UnitPriceSnapshot = c.UnitPrice,
                    Quantity = c.Quantity,
                    LineTotal = c.LineTotal,
                }));
                settings.UpdatedAt = now.ToString("o");
                tran.Update(settings);
                tran.DeleteAll<ActiveCartItems>();
            });

            StatusMessage = $"Order saved ({order!.OrderNumber})";
            return order;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Checkout failed. {ex.Message}";
            return null;
        }
    }

    public async Task<Orders?> GetOrder(int orderId)
    {
        try
        {
            await Init();
            return await conn!.Table<Orders>().Where(o => o.Id == orderId).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read the order. {ex.Message}";
            return null;
        }
    }

    public async Task<List<OrderItems>> GetOrderItems(int orderId)
    {
        try
        {
            await Init();
            return await conn!.Table<OrderItems>().Where(i => i.OrderId == orderId).ToListAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read order items. {ex.Message}";
            return new List<OrderItems>();
        }
    }

    public async Task<List<Orders>> GetOrders(string paymentMethod, string? search)
    {
        try
        {
            await Init();
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            var orders = await conn!.Table<Orders>().Where(o => o.CreatedDate == today).OrderByDescending(o => o.CreatedAt).ToListAsync();
            if (paymentMethod != "All")
                orders = orders.Where(o => o.PaymentMethod == paymentMethod).ToList();
            if (!string.IsNullOrWhiteSpace(search))
            {
                string q = search.Trim();
                orders = orders.Where(o => o.OrderNumber.Contains(q, StringComparison.OrdinalIgnoreCase)
                                        || o.ReceiptCode.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return orders;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read orders. {ex.Message}";
            return new List<Orders>();
        }
    }

    public async Task<SalesSummary> GetTodaySales(string paymentMethod = "All")
    {
        var result = new SalesSummary();
        try
        {
            await Init();
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string where = "CreatedDate = ? AND Status = 'Paid' AND (? = 'All' OR PaymentMethod = ?)";
            result.OrderCount = await conn!.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Orders WHERE " + where, today, paymentMethod, paymentMethod);
            result.TotalSales = (decimal)await conn.ExecuteScalarAsync<double>("SELECT COALESCE(SUM(TotalAmount), 0) FROM Orders WHERE " + where, today, paymentMethod, paymentMethod);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read today's sales. {ex.Message}";
        }
        return result;
    }
}

