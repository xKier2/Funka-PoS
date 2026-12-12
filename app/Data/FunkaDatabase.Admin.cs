using System.Text.Json;
using System.Text.RegularExpressions;
using Funka.Services;

namespace Funka.Data;

/// <summary>One option group of a product with its choices, as the admin Edit/Add Product screen edits it.</summary>
public class ProductGroupEdit
{
    public MenuOptionGroups Group { get; set; } = new MenuOptionGroups();
    public List<MenuOptionChoices> Choices { get; set; } = new List<MenuOptionChoices>();
}

/// <summary>Admin panel queries (Products, Edit/Add Product, Cashiers, Revenue). Same pattern as the rest of
/// FunkaDatabase: Init() first, errors go to StatusMessage.</summary>
public partial class FunkaDatabase
{
    // ---------- Staff (Admin - Cashiers) ----------

    /// <summary>Cashier accounts (admins are not listed), by employee ID. search matches ID or full name.</summary>
    public async Task<List<Employees>> GetStaff(string? search)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            var staff = await conn!.Table<Employees>().Where(e => e.Role == "Cashier")
                .OrderBy(e => e.EmployeeCode).ToListAsync();
            if (!string.IsNullOrWhiteSpace(search))
            {
                string q = InputGuard.SanitizeText(search, InputGuard.MaxSearchLength, stripFormulaPrefix: false);
                if (q != "")
                    staff = staff.Where(e => e.EmployeeCode.Contains(q, StringComparison.OrdinalIgnoreCase)
                                          || e.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            return staff;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetStaff] {ex}");
            StatusMessage = "Could not load staff accounts.";
        }
        return new List<Employees>();
    }

    /// <summary>Creates a cashier account. Returns "" on success, otherwise the reason it was refused.</summary>
    public async Task<string> AddCashier(string employeeCode, string fullName, string password)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            if (string.IsNullOrWhiteSpace(employeeCode) || string.IsNullOrWhiteSpace(fullName))
                return "Enter the employee ID and full name.";

            string code = employeeCode.Trim();
            if (!Regex.IsMatch(code, @"^[0-9]+$"))
                return "Employee ID must contain numbers only.";
            if (code.Length < 3 || code.Length > InputGuard.MaxEmployeeIdLength)
                return $"Employee ID must be 3 to {InputGuard.MaxEmployeeIdLength} digits.";

            string cleanName = InputGuard.SanitizePersonName(fullName);
            if (cleanName.Length < 2)
                return "Enter a valid full name (letters, spaces, hyphens, and periods only).";

            if (!Regex.IsMatch(password ?? "", @"^[0-9]+$"))
                return "Password must contain numbers only.";
            if (password!.Length < InputGuard.MinPasswordLength || password.Length > InputGuard.MaxPasswordLength)
                return $"The password must be {InputGuard.MinPasswordLength} to {InputGuard.MaxPasswordLength} digits.";

            if (await conn!.Table<Employees>().Where(e => e.EmployeeCode == code).CountAsync() > 0)
                return string.Format("{0} is already used by another account.", code);

            await conn.InsertAsync(NewEmployee(code, cleanName, "Cashier", password));
            return "";
        }
        catch (UnauthorizedAccessException ex)
        {
            return ex.Message;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.AddCashier] {ex}");
            StatusMessage = "Could not create the cashier account.";
            return StatusMessage;
        }
    }

    /// <summary>Active/Disabled toggle. A disabled account can't sign in.</summary>
    public async Task SetEmployeeActive(int employeeId, bool active)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            await conn!.ExecuteAsync("UPDATE Employees SET IsActive = ? WHERE Id = ? AND Role = 'Cashier'", active, employeeId);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.SetEmployeeActive] {ex}");
            StatusMessage = "Could not update the account status.";
            throw;
        }
    }

    /// <summary>Deletes a cashier account from SQLite (never removes Admin accounts).</summary>
    public async Task RemoveCashier(int employeeId)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            await conn!.ExecuteAsync("DELETE FROM Employees WHERE Id = ? AND Role = 'Cashier'", employeeId);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.RemoveCashier] {ex}");
            StatusMessage = "Could not remove the account.";
            throw;
        }
    }

    /// <summary>Sets a new password (Reset Password). Returns "" on success, otherwise the reason.</summary>
    public async Task<string> ResetPassword(int employeeId, string newPassword)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            if (!Regex.IsMatch(newPassword ?? "", @"^[0-9]+$"))
                return "Password must contain numbers only.";
            if (newPassword!.Length < InputGuard.MinPasswordLength || newPassword.Length > InputGuard.MaxPasswordLength)
                return $"The password must be {InputGuard.MinPasswordLength} to {InputGuard.MaxPasswordLength} digits.";
            byte[] salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
            await conn!.ExecuteAsync("UPDATE Employees SET PasswordSalt = ?, PasswordHash = ? WHERE Id = ? AND Role = 'Cashier'",
                Convert.ToBase64String(salt), HashPassword(newPassword, salt), employeeId);
            return "";
        }
        catch (UnauthorizedAccessException ex)
        {
            return ex.Message;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.ResetPassword] {ex}");
            StatusMessage = "Could not reset the password.";
            return StatusMessage;
        }
    }

    // ---------- Products (Admin - Products, Edit / Add Product) ----------

    /// <summary>Every product on the menu (available and sold out), in menu order. Deleted products are not listed.</summary>
    public async Task<List<MenuItems>> GetAdminProducts()
    {
        try
        {
            InputGuard.EnsureAuthenticated();
            await Init();
            return await conn!.Table<MenuItems>().Where(i => i.IsActive).OrderBy(i => i.SortOrder).ToListAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetAdminProducts] {ex}");
            StatusMessage = "Could not read products.";
        }
        return new List<MenuItems>();
    }

    public async Task<MenuItems?> GetProduct(int menuItemId)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            return await conn!.Table<MenuItems>().Where(i => i.Id == menuItemId).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetProduct] {ex}");
            StatusMessage = "Could not read the product.";
        }
        return null;
    }

    /// <summary>A product's option groups with their choices, in order.</summary>
    public async Task<List<ProductGroupEdit>> GetProductGroups(int menuItemId)
    {
        var result = new List<ProductGroupEdit>();
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            var groups = await conn!.Table<MenuOptionGroups>().Where(g => g.MenuItemId == menuItemId)
                .OrderBy(g => g.SortOrder).ToListAsync();
            foreach (var g in groups)
            {
                var choices = await conn.Table<MenuOptionChoices>().Where(c => c.OptionGroupId == g.Id)
                    .OrderBy(c => c.SortOrder).ToListAsync();
                result.Add(new ProductGroupEdit { Group = g, Choices = choices });
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetProductGroups] {ex}");
            StatusMessage = "Could not read the option groups.";
        }
        return result;
    }

    /// <summary>Number of option groups per product id (Products list "3 option groups").</summary>
    public async Task<Dictionary<int, int>> GetGroupCounts()
    {
        var counts = new Dictionary<int, int>();
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            foreach (var g in await conn!.Table<MenuOptionGroups>().ToListAsync())
                counts[g.MenuItemId] = counts.GetValueOrDefault(g.MenuItemId) + 1;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetGroupCounts] {ex}");
            StatusMessage = "Could not count option groups.";
        }
        return counts;
    }

    /// <summary>Available / Sold Out toggle. Sold-out products are hidden from the cashier's Home menu.</summary>
    public async Task SetProductAvailable(int menuItemId, bool available)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            await conn!.ExecuteAsync("UPDATE MenuItems SET IsAvailable = ? WHERE Id = ?", available, menuItemId);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.SetProductAvailable] {ex}");
            StatusMessage = "Could not update product availability.";
            throw;
        }
    }

    /// <summary>Saves a product and replaces its option groups, in one transaction (Save Changes / Create Product).
    /// item.Id = 0 creates a new product. Returns the product id, or 0 if it failed (see StatusMessage).</summary>
    public async Task<int> SaveProduct(MenuItems item, List<ProductGroupEdit> groups)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            var categories = await conn!.Table<Categories>().ToListAsync();
            var category = categories.FirstOrDefault(c => c.Id == item.CategoryId);
            if (category == null)
            {
                StatusMessage = "Choose a category.";
                return 0;
            }

            string cleanName = InputGuard.SanitizeText(item.Name, InputGuard.MaxProductNameLength);
            if (cleanName == "")
            {
                StatusMessage = "Enter a valid product name.";
                return 0;
            }
            if (item.BasePrice <= 0 || item.BasePrice > InputGuard.MaxUnitPrice)
            {
                StatusMessage = $"Enter a base price between ₱1.00 and ₱{InputGuard.MaxUnitPrice:N2}.";
                return 0;
            }

            string cleanHero = InputGuard.SanitizeText(item.HeroSubtitle, InputGuard.MaxSubtitleLength);
            string cleanSub = InputGuard.SanitizeText(item.Subtitle, InputGuard.MaxSubtitleLength);
            item.Name = cleanName;
            item.HeroSubtitle = cleanHero;
            item.Subtitle = cleanSub != "" ? cleanSub : cleanHero;
            if (item.HeroSubtitle == "")
                item.HeroSubtitle = item.Subtitle;

            // Sanitize allergens list
            var sanitizedAllergens = GetAllergens(item)
                .Select(a => InputGuard.SanitizeText(a, InputGuard.MaxAllergenLength))
                .Where(a => a != "")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(20)
                .ToList();
            SetAllergens(item, sanitizedAllergens);

            // Validate and sanitize every option group and choice
            foreach (var edit in groups)
            {
                string groupName = InputGuard.SanitizeText(edit.Group.Name, InputGuard.MaxGroupNameLength);
                if (groupName == "")
                {
                    StatusMessage = "Every option group needs a valid name.";
                    return 0;
                }
                edit.Group.Name = groupName;
                edit.Group.SelectionMode = edit.Group.SelectionMode == "multi" ? "multi" : "single";

                var validChoices = new List<MenuOptionChoices>();
                foreach (var c in edit.Choices)
                {
                    string choiceLabel = InputGuard.SanitizeText(c.Label, InputGuard.MaxChoiceLabelLength);
                    if (choiceLabel == "")
                        continue;
                    if (c.PriceDelta < 0 || c.PriceDelta > InputGuard.MaxUnitPrice)
                    {
                        StatusMessage = $"Option price for \"{choiceLabel}\" must be between ₱0.00 and ₱{InputGuard.MaxUnitPrice:N2}.";
                        return 0;
                    }
                    c.Label = choiceLabel;
                    c.Summary = InputGuard.SanitizeText(c.Summary, InputGuard.MaxChoiceLabelLength);
                    if (c.CartLabel != "-")
                        c.CartLabel = InputGuard.SanitizeText(c.CartLabel, InputGuard.MaxChoiceLabelLength);
                    validChoices.Add(c);
                }
                if (validChoices.Count == 0)
                {
                    StatusMessage = $"Option group \"{groupName}\" needs at least one valid choice.";
                    return 0;
                }
                edit.Choices = validChoices;
            }

            if (item.ImageKey == "")
                item.ImageKey = category.IconKey; // no photo picker in the design: use the category's picture
            item.IsActive = true;
            if (item.Id == 0)
                item.SortOrder = (await conn.ExecuteScalarAsync<int>("SELECT COALESCE(MAX(SortOrder), 0) FROM MenuItems")) + 1;

            await conn.RunInTransactionAsync(tran =>
            {
                if (item.Id == 0)
                    tran.Insert(item);
                else
                    tran.Update(item);

                // Replace the option groups and choices
                foreach (var old in tran.Table<MenuOptionGroups>().Where(g => g.MenuItemId == item.Id).ToList())
                {
                    tran.Execute("DELETE FROM MenuOptionChoices WHERE OptionGroupId = ?", old.Id);
                    tran.Delete(old);
                }
                int groupOrder = 0;
                foreach (var edit in groups)
                {
                    var g = edit.Group;
                    g.Id = 0;
                    g.MenuItemId = item.Id;
                    g.SortOrder = groupOrder++;
                    tran.Insert(g);
                    int choiceOrder = 0;
                    foreach (var c in edit.Choices)
                    {
                        c.Id = 0;
                        c.OptionGroupId = g.Id;
                        c.SortOrder = choiceOrder++;
                        tran.Insert(c);
                    }
                }
            });
            return item.Id;
        }
        catch (UnauthorizedAccessException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.SaveProduct] {ex}");
            StatusMessage = "Could not save the product.";
        }
        return 0;
    }

    /// <summary>Removes a product from the menu. Past orders keep their own copy of its name and price.</summary>
    public async Task DeleteProduct(int menuItemId)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            await conn!.ExecuteAsync("UPDATE MenuItems SET IsActive = 0, IsAvailable = 0 WHERE Id = ?", menuItemId);
            await conn.ExecuteAsync("DELETE FROM ActiveCartItems WHERE MenuItemId = ?", menuItemId);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.DeleteProduct] {ex}");
            StatusMessage = "Could not delete the product.";
            throw;
        }
    }

    // Allergens are stored as a JSON list in MenuItems.AllergensJson; these keep JSON out of the pages.
    public static List<string> GetAllergens(MenuItems item)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(item.AllergensJson))
                return new List<string>();
            return JsonSerializer.Deserialize<List<string>>(item.AllergensJson) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    public static void SetAllergens(MenuItems item, List<string> allergens)
    {
        item.AllergensJson = JsonSerializer.Serialize(allergens);
    }

#if DEBUG
    /// <summary>DEBUG only (DebugScreens): sets an account's name and last sign-in to match the Figma Cashiers frame.</summary>
    public async Task DebugSetStaff(string employeeCode, string fullName, DateTime lastSignIn)
    {
        await Init();
        await conn!.ExecuteAsync("UPDATE Employees SET FullName = ?, LastSignInAt = ? WHERE EmployeeCode = ?",
            fullName, lastSignIn.ToString("o"), employeeCode);
    }
#endif

    // ---------- Revenue (Admin - Revenue) ----------

    /// <summary>Paid orders from fromDate to toDate (whole days, inclusive), newest first.</summary>
    public async Task<List<Orders>> GetPaidOrders(DateTime fromDate, DateTime toDate)
    {
        try
        {
            InputGuard.EnsureAdmin();
            await Init();
            string from = fromDate.ToString("yyyy-MM-dd");
            string to = toDate.ToString("yyyy-MM-dd");
            return await conn!.QueryAsync<Orders>(
                "SELECT * FROM Orders WHERE Status = 'Paid' AND CreatedDate >= ? AND CreatedDate <= ? ORDER BY CreatedAt DESC",
                from, to);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FunkaDatabase.GetPaidOrders] {ex}");
            StatusMessage = "Could not load revenue orders.";
        }
        return new List<Orders>();
    }
}
