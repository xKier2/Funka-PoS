using System.Text.Json;
using System.Text.RegularExpressions;
using SQLite;
using Funka.Models;
using Funka.Services;

namespace Funka.Data;

/// <summary>The app's SQLite database (funka_pos.db3). One instance lives at App.Db.
/// Same pattern as the lab's StudentRepository: Init() on first use, StatusMessage on errors.</summary>
public partial class FunkaDatabase
{
    string _dbPath;

    public string StatusMessage { get; set; } = "";

    private SQLiteAsyncConnection? conn;

    public FunkaDatabase(string dbPath)
    {
        _dbPath = dbPath;
    }

    private async Task Init()
    {
        if (conn != null)
            return;

        conn = new SQLiteAsyncConnection(_dbPath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);

        await conn.ExecuteAsync("PRAGMA foreign_keys = ON;");
        await conn.ExecuteScalarAsync<string>("PRAGMA journal_mode = WAL;"); // returns the new mode

        await conn.CreateTableAsync<PosSettings>();
        await conn.CreateTableAsync<Categories>();
        await conn.CreateTableAsync<MenuItems>();
        await conn.CreateTableAsync<MenuOptionGroups>();
        await conn.CreateTableAsync<MenuOptionChoices>();
        await conn.CreateTableAsync<ActiveCartItems>();
        await conn.CreateTableAsync<Orders>();
        await conn.CreateTableAsync<OrderItems>();
        await conn.CreateTableAsync<Employees>();

        // First run only: fill the menu and settings.
        if (await conn.Table<Categories>().CountAsync() == 0)
            await Seed();
        if (await conn.Table<Employees>().CountAsync() == 0)
            await SeedEmployees();
        else
            await MigrateLegacyStarterCashier();
        if (await conn.Table<Employees>().Where(e => e.Role == "Admin").CountAsync() == 0)
            await conn.InsertAsync(NewEmployee(SeedAdminCode, "Store Admin", "Admin", SeedAdminPassword));
    }

    private static Employees NewEmployee(string code, string fullName, string role, string password)
    {
        byte[] salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        return new Employees
        {
            EmployeeCode = code.Trim().ToUpperInvariant(),
            FullName = fullName.Trim(),
            Role = role,
            PasswordSalt = Convert.ToBase64String(salt),
            PasswordHash = HashPassword(password, salt),
            IsActive = true,
        };
    }

    // ---------- Staff sign-in ----------

    // Starter account for a fresh install (numeric-only 0-9 to match LoginPage validation).
    public const string SeedEmployeeCode = "0104";
    public const string SeedEmployeePassword = "010400";
    // Default admin account (requested by the owner). Signing in with it opens the admin panel.
    public const string SeedAdminCode = "123";
    public const string SeedAdminPassword = "123";

    private async Task SeedEmployees()
    {
        await conn!.InsertAsync(NewEmployee(SeedEmployeeCode, "Store Cashier", "Cashier", SeedEmployeePassword));
    }

    // Upgrades the old unreachable non-numeric starter account ("EMP-0104") on existing dev DBs so it can sign in.
    private async Task MigrateLegacyStarterCashier()
    {
        var legacy = await conn!.Table<Employees>()
            .Where(e => e.EmployeeCode == "EMP-0104" && e.Role == "Cashier" && e.LastSignInAt == "")
            .FirstOrDefaultAsync();
        if (legacy == null)
            return;
        if (await conn.Table<Employees>().Where(e => e.EmployeeCode == SeedEmployeeCode).CountAsync() > 0)
            return;

        byte[] salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        legacy.EmployeeCode = SeedEmployeeCode;
        legacy.PasswordSalt = Convert.ToBase64String(salt);
        legacy.PasswordHash = HashPassword(SeedEmployeePassword, salt);
        await conn.UpdateAsync(legacy);
    }

    private static string HashPassword(string password, byte[] salt)
    {
        byte[] hash = System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            password, salt, 100_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(hash);
    }

    /// <summary>Checks an employee ID and password. Returns the employee, or null if they don't match.</summary>
    public async Task<Employees?> SignIn(string employeeCode, string password)
    {
        try
        {
            await Init();
            string code = (employeeCode ?? "").Trim().ToUpperInvariant();
            if (code == "" || code.Length > InputGuard.MaxEmployeeIdLength || !Regex.IsMatch(code, @"^[0-9]+$"))
                return null;
            if (string.IsNullOrEmpty(password) || password.Length > InputGuard.MaxPasswordLength || !Regex.IsMatch(password, @"^[0-9]+$"))
                return null;

            var employee = await conn!.Table<Employees>()
                .Where(e => e.EmployeeCode == code && e.IsActive).FirstOrDefaultAsync();
            if (employee == null)
                return null;

            byte[] salt = Convert.FromBase64String(employee.PasswordSalt);
            byte[] expected = Convert.FromBase64String(employee.PasswordHash);
            byte[] actual = Convert.FromBase64String(HashPassword(password, salt));
            if (!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(expected, actual))
                return null;

            employee.LastSignInAt = DateTime.Now.ToString("o"); // Cashiers screen "Last sign-in"
            await conn.UpdateAsync(employee);
            return employee;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.SignIn] {ex}");
            StatusMessage = "Unable to verify credentials right now.";
        }
        return null;
    }

    // ---------- First-run seeder ----------

    private async Task Seed()
    {
        await conn!.RunInTransactionAsync(tran =>
        {
            tran.Insert(new PosSettings
            {
                Id = 1,
                StoreName = "Funka",
                StoreChineseName = "中国菜",
                TerminalCode = "POS-01",
                CurrencySymbol = "₱",
                VatRate = 0.12m,
                IsVatInclusive = true,
                DefaultOrderType = "Dine-In",
                EnableOrderSound = true,
                AutoOpenReceipt = false,
                QrPhImagePath = "brand_qrph.png",
                OrderSequenceCounter = 0,
                UpdatedAt = DateTime.Now.ToString("o"),
            });

            // The 4 categories ("All" is not a row; it means no filter).
            var categoryIds = new Dictionary<Category, int>();
            var categories = new List<(Category Cat, string Icon)>
            {
                (Category.Mains, "food_hot_pot.png"),
                (Category.Dumplings, "food_xiao_long_bao.png"),
                (Category.Desserts, "food_tang_yuan.png"),
                (Category.Beverages, "food_milk_tea.png"),
            };
            int sort = 0;
            foreach (var c in categories)
            {
                var row = new Categories
                {
                    Code = c.Cat.ToString().ToLower(),
                    Name = c.Cat.ToString(),
                    IconKey = c.Icon,
                    SortOrder = sort++,
                    IsActive = true,
                };
                tran.Insert(row);
                categoryIds[c.Cat] = row.Id;
            }

            // The 8 dishes with their option groups and choices, from MenuData.
            int itemSort = 0;
            foreach (var dish in MenuData.Items)
            {
                var item = new MenuItems
                {
                    CategoryId = categoryIds[dish.Category],
                    Name = dish.Name,
                    Subtitle = dish.CardSubtitle,
                    HeroSubtitle = dish.HeroSubtitle,
                    BasePrice = dish.Price,
                    ImageKey = dish.Image,
                    AllergensJson = JsonSerializer.Serialize(dish.Allergens),
                    IsAvailable = true,
                    IsActive = true,
                    SortOrder = itemSort++,
                };
                tran.Insert(item);

                int groupSort = 0;
                foreach (var g in dish.Options)
                {
                    var group = new MenuOptionGroups
                    {
                        MenuItemId = item.Id,
                        Name = g.Title,
                        SelectionMode = "single",
                        IconKey = g.Icon,
                        IconCoral = g.IconCoral,
                        AccentMode = g.Accent.ToString(),
                        IsRequired = true,
                        SortOrder = groupSort++,
                    };
                    tran.Insert(group);

                    for (int i = 0; i < g.Choices.Count; i++)
                    {
                        var ch = g.Choices[i];
                        tran.Insert(new MenuOptionChoices
                        {
                            OptionGroupId = group.Id,
                            Label = ch.Label,
                            PriceDelta = ch.Price,
                            Summary = ch.Summary ?? "",
                            CartLabel = ch.CartLabel == null ? "" : (ch.CartLabel == "" ? "-" : ch.CartLabel),
                            IsDefault = i == g.DefaultIndex,
                            IsAvailable = true,
                            SortOrder = i,
                        });
                    }
                }
            }
        });
    }

    // ---------- Settings and categories ----------

    public async Task<PosSettings?> GetSettings()
    {
        try
        {
            await Init();
            return await conn!.Table<PosSettings>().Where(s => s.Id == 1).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read settings. {0}", ex.Message);
        }
        return null;
    }

    /// <summary>Saves the Settings screen's preferences (default order type, sound, auto-open receipt).</summary>
    public async Task SaveSettings(PosSettings settings)
    {
        try
        {
            await Init();
            settings.UpdatedAt = DateTime.Now.ToString("o");
            await conn!.UpdateAsync(settings);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to save settings. {0}", ex.Message);
            throw; // the Settings page catches this and tells the cashier
        }
    }

    public async Task<List<Categories>> GetCategories()
    {
        try
        {
            await Init();
            return await conn!.Table<Categories>().Where(c => c.IsActive).OrderBy(c => c.SortOrder).ToListAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read categories. {0}", ex.Message);
        }
        return new List<Categories>();
    }

    // ---------- Menu (Home grid and dish sheet) ----------

    /// <summary>Active dishes in a category ("" or null = all), whose name contains <paramref name="query"/>
    /// (case-insensitive). Returned as Dish objects with their options, ready for the screens.</summary>
    public async Task<List<Dish>> GetMenu(string? categoryCode, string? query)
    {
        var result = new List<Dish>();
        try
        {
            await Init();

            var categories = await conn!.Table<Categories>().ToListAsync();
            var items = await conn.Table<MenuItems>().Where(i => i.IsActive && i.IsAvailable).OrderBy(i => i.SortOrder).ToListAsync();

            if (!string.IsNullOrEmpty(categoryCode))
            {
                var cat = categories.FirstOrDefault(c => c.Code == categoryCode);
                items = items.Where(i => cat != null && i.CategoryId == cat.Id).ToList();
            }
            if (!string.IsNullOrWhiteSpace(query))
            {
                string q = InputGuard.SanitizeText(query, InputGuard.MaxSearchLength, stripFormulaPrefix: false);
                if (q != "")
                    items = items.Where(i => i.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            var groups = await conn.Table<MenuOptionGroups>().OrderBy(g => g.SortOrder).ToListAsync();
            var choices = await conn.Table<MenuOptionChoices>().OrderBy(c => c.SortOrder).ToListAsync();

            foreach (var item in items)
            {
                var options = new List<OptionGroup>();
                foreach (var g in groups.Where(g => g.MenuItemId == item.Id))
                {
                    var rows = choices.Where(c => c.OptionGroupId == g.Id && c.IsAvailable).ToList();
                    if (rows.Count == 0)
                        continue; // Guard against empty option groups causing out-of-range indexing on HomePage

                    var list = new List<OptionChoice>();
                    foreach (var c in rows)
                    {
                        string? summary = c.Summary == "" ? null : c.Summary;
                        string? cart = c.CartLabel == "" ? null : (c.CartLabel == "-" ? "" : c.CartLabel);
                        list.Add(new OptionChoice(c.Label, Math.Max(0m, c.PriceDelta), summary, cart) { Id = c.Id });
                    }
                    int def = Math.Max(0, rows.FindIndex(c => c.IsDefault));
                    if (!Enum.TryParse<AccentMode>(g.AccentMode, ignoreCase: true, out AccentMode accent))
                        accent = AccentMode.Never;
                    options.Add(new OptionGroup(g.Name, g.IconKey, g.IconCoral, accent, def, list));
                }

                var catRow = categories.FirstOrDefault(c => c.Id == item.CategoryId);
                if (catRow == null || !Enum.TryParse<Category>(catRow.Name, ignoreCase: true, out Category parsedCategory))
                    parsedCategory = Category.Mains;

                List<string> allergens;
                try
                {
                    allergens = JsonSerializer.Deserialize<List<string>>(item.AllergensJson) ?? new List<string>();
                }
                catch
                {
                    allergens = new List<string>();
                }

                result.Add(new Dish(item.Name.ToLowerInvariant().Replace(" ", ""), item.Name, item.Subtitle, item.HeroSubtitle,
                    item.BasePrice, parsedCategory, item.ImageKey, allergens, options) { DbId = item.Id });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetMenu] {ex}");
            StatusMessage = "Could not read the menu.";
        }
        return result;
    }

    // ---------- Active cart ----------

    public async Task<List<ActiveCartItems>> GetCart()
    {
        try
        {
            await Init();
            return await conn!.Table<ActiveCartItems>().OrderBy(c => c.Id).ToListAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read the cart. {0}", ex.Message);
        }
        return new List<ActiveCartItems>();
    }

    /// <summary>Adds a dish with the chosen option indexes. The same dish with the same options adds to its quantity.</summary>
    public async Task AddToCart(Dish dish, int[] selected, int quantity)
    {
        try
        {
            await Init();

            if (quantity < 1 || quantity > InputGuard.MaxLineQuantity)
                throw new ArgumentOutOfRangeException(nameof(quantity), $"Quantity must be between 1 and {InputGuard.MaxLineQuantity}.");

            if (selected.Length != dish.Options.Count)
                throw new ArgumentException("Invalid option selection.");
            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i] < 0 || selected[i] >= dish.Options[i].Choices.Count)
                    throw new ArgumentOutOfRangeException(nameof(selected), "Selected option choice is out of range.");
            }

            var line = new CartLine(dish, selected, quantity); // computes prices and the summary text
            var choiceIds = dish.Options.Select((g, i) => g.Choices[selected[i]].Id).ToList();
            string json = JsonSerializer.Serialize(choiceIds);

            var existing = await conn!.Table<ActiveCartItems>()
                .Where(c => c.MenuItemId == dish.DbId && c.SelectedOptionsJson == json)
                .FirstOrDefaultAsync();

            if (existing != null)
            {
                int newQty = Math.Min(InputGuard.MaxLineQuantity, existing.Quantity + quantity);
                existing.Quantity = newQty;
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
            StatusMessage = string.Format("Added {0} × {1}", quantity, dish.Name);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.AddToCart] {ex}");
            StatusMessage = $"Could not add {dish.Name} to the order.";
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
            StatusMessage = string.Format("Failed to remove {0}. Error: {1}", item.ItemNameSnapshot, ex.Message);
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
            StatusMessage = string.Format("Failed to clear the cart. {0}", ex.Message);
        }
    }

    /// <summary>The order number the next checkout will get, e.g. "#FNK-0001" (nothing is saved).</summary>
    public async Task<string> PeekNextOrderNumber()
    {
        var settings = await GetSettings();
        int next = (settings?.OrderSequenceCounter ?? 0) + 1;
        return $"#FNK-{next:D4}";
    }

    // ---------- Checkout (one transaction) ----------

    /// <summary>Turns the active cart into a paid order. Everything happens in one transaction: the counter,
    /// the Orders row, the OrderItems rows and clearing the cart all succeed or all roll back.
    /// Returns the new order, or null on failure (see StatusMessage).</summary>
    public async Task<Orders?> Checkout(string orderType, string paymentMethod, string paymentReference, decimal amountTendered)
    {
        try
        {
            InputGuard.EnsureAuthenticated();
            await Init();

            if (orderType != "Dine-In" && orderType != "Takeout")
            {
                StatusMessage = "Invalid order type.";
                return null;
            }
            if (paymentMethod != "Cash" && paymentMethod != "QRPh")
            {
                StatusMessage = "Invalid payment method.";
                return null;
            }
            string? cleanRef = InputGuard.ValidateReference(paymentReference);
            if (cleanRef == null)
            {
                StatusMessage = "Reference number may only contain letters, numbers, and hyphens (up to 24 characters).";
                return null;
            }

            Orders? order = null;
            string? validationError = null;

            await conn!.RunInTransactionAsync(tran =>
            {
                var cart = tran.Table<ActiveCartItems>().OrderBy(c => c.Id).ToList();
                if (cart.Count == 0)
                {
                    validationError = "The cart is empty.";
                    return;
                }

                // 1. Money. Prices already include VAT.
                decimal subtotal = cart.Sum(c => c.LineTotal);
                decimal total = subtotal;
                if (total <= 0 || total > InputGuard.MaxCashTendered)
                {
                    validationError = "Order total is out of valid range.";
                    return;
                }

                decimal tendered;
                if (paymentMethod == "Cash")
                {
                    if (amountTendered < 0 || amountTendered > InputGuard.MaxCashTendered)
                    {
                        validationError = "Cash received amount is invalid.";
                        return;
                    }
                    // amountTendered == 0 is allowed only for automated exact-amount debug seeding; otherwise require >= total
                    tendered = amountTendered == 0 ? total : amountTendered;
                    if (tendered < total)
                    {
                        validationError = "Cash received is less than the total amount.";
                        return;
                    }
                }
                else
                {
                    tendered = total;
                }

                // 2. Next number from the settings row.
                var settings = tran.Get<PosSettings>(1);
                settings.OrderSequenceCounter++;
                int seq = settings.OrderSequenceCounter;
                var now = DateTime.Now;
                decimal vat = Math.Round(total * settings.VatRate / (1 + settings.VatRate), 2);

                // 3. Summary text: first 2 items, then "· +N more".
                var firstTwo = cart.Take(2).Select(c => $"{c.Quantity}× {c.ItemNameSnapshot}");
                string summary = string.Join(" · ", firstTwo);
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
                    Subtotal = subtotal,
                    VatRate = settings.VatRate,
                    VatAmount = vat,
                    TotalAmount = total,
                    AmountTendered = tendered,
                    ChangeAmount = tendered - total,
                    PaymentReference = cleanRef,
                    CreatedDate = now.ToString("yyyy-MM-dd"),
                    CreatedAt = now.ToString("o"),
                };

                // 4. Save the order, its lines, the counter, and empty the cart.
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

            if (validationError != null)
            {
                StatusMessage = validationError;
                return null;
            }

            StatusMessage = string.Format("Order saved ({0})", order!.OrderNumber);
            return order;
        }
        catch (UnauthorizedAccessException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.Checkout] {ex}");
            StatusMessage = "Checkout could not be completed. Please try again.";
        }
        return null;
    }

#if DEBUG
    /// <summary>DEBUG only (DebugScreens): empties the cart and orders and sets the order counter.</summary>
    public async Task DebugReset(int counter)
    {
        await Init();
        await conn!.DeleteAllAsync<ActiveCartItems>();
        await conn.DeleteAllAsync<OrderItems>();
        await conn.DeleteAllAsync<Orders>();
        await conn.ExecuteAsync("UPDATE PosSettings SET OrderSequenceCounter = ? WHERE Id = 1", counter);
    }

    /// <summary>DEBUG only: moves an order to a set time (to match the Figma Order History list).</summary>
    public async Task DebugSetOrderTime(int orderId, DateTime when)
    {
        await Init();
        await conn!.ExecuteAsync("UPDATE Orders SET CreatedAt = ?, CreatedDate = ? WHERE Id = ?",
            when.ToString("o"), when.ToString("yyyy-MM-dd"), orderId);
    }
#endif

    // ---------- Orders (receipt, history, today's sales) ----------

    public async Task<Orders?> GetOrder(int orderId)
    {
        try
        {
            await Init();
            return await conn!.Table<Orders>().Where(o => o.Id == orderId).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read the order. {0}", ex.Message);
        }
        return null;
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
            StatusMessage = string.Format("Failed to read the order items. {0}", ex.Message);
        }
        return new List<OrderItems>();
    }

    /// <summary>Today's orders (Order History), newest first. paymentMethod: "All", "QRPh" or "Cash".
    /// search matches the order number or the receipt code.</summary>
    public async Task<List<Orders>> GetOrders(string paymentMethod, string? search)
    {
        try
        {
            await Init();
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            var orders = await conn!.Table<Orders>().Where(o => o.CreatedDate == today)
                .OrderByDescending(o => o.CreatedAt).ToListAsync();
            if (paymentMethod != "All")
                orders = orders.Where(o => o.PaymentMethod == paymentMethod).ToList();
            if (!string.IsNullOrWhiteSpace(search))
            {
                string q = InputGuard.SanitizeText(search, InputGuard.MaxSearchLength, stripFormulaPrefix: false);
                if (q != "")
                    orders = orders.Where(o => o.OrderNumber.Contains(q, StringComparison.OrdinalIgnoreCase)
                                            || o.ReceiptCode.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return orders;
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read orders. {0}", ex.Message);
        }
        return new List<Orders>();
    }

    /// <summary>Paid orders and sales for today. paymentMethod "All", "QRPh" or "Cash"
    /// (Order History chip counts, Settings "orders saved today" and the shift summary).</summary>
    public async Task<SalesSummary> GetTodaySales(string paymentMethod = "All")
    {
        var result = new SalesSummary();
        try
        {
            await Init();
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            string where = "CreatedDate = ? AND Status = 'Paid' AND (? = 'All' OR PaymentMethod = ?)";
            result.OrderCount = await conn!.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Orders WHERE " + where, today, paymentMethod, paymentMethod);
            result.TotalSales = (decimal)await conn.ExecuteScalarAsync<double>(
                "SELECT COALESCE(SUM(TotalAmount), 0) FROM Orders WHERE " + where, today, paymentMethod, paymentMethod);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read today's sales. {0}", ex.Message);
        }
        return result;
    }
}
