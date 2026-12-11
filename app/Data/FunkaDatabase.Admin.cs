using System.Text.Json;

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
            await Init();
            var staff = await conn!.Table<Employees>().Where(e => e.Role == "Cashier")
                .OrderBy(e => e.EmployeeCode).ToListAsync();
            if (!string.IsNullOrWhiteSpace(search))
                staff = staff.Where(e => e.EmployeeCode.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)
                                      || e.FullName.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            return staff;
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read staff. {0}", ex.Message);
        }
        return new List<Employees>();
    }

    /// <summary>Creates a cashier account. Returns "" on success, otherwise the reason it was refused.</summary>
    public async Task<string> AddCashier(string employeeCode, string fullName, string password)
    {
        try
        {
            await Init();
            if (string.IsNullOrWhiteSpace(employeeCode) || string.IsNullOrWhiteSpace(fullName))
                return "Enter the employee ID and full name.";
            if (password.Length < 6)
                return "The password needs at least 6 characters.";
            string code = employeeCode.Trim().ToUpperInvariant();
            if (await conn!.Table<Employees>().Where(e => e.EmployeeCode == code).CountAsync() > 0)
                return string.Format("{0} is already used by another account.", code);

            await conn.InsertAsync(NewEmployee(code, fullName, "Cashier", password));
            return "";
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to add the cashier. {0}", ex.Message);
            return StatusMessage;
        }
    }

    /// <summary>Active/Disabled toggle. A disabled account can't sign in.</summary>
    public async Task SetEmployeeActive(int employeeId, bool active)
    {
        try
        {
            await Init();
            await conn!.ExecuteAsync("UPDATE Employees SET IsActive = ? WHERE Id = ?", active, employeeId);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to update the account. {0}", ex.Message);
            throw;
        }
    }

    /// <summary>Sets a new password (Reset Password). Returns "" on success, otherwise the reason.</summary>
    public async Task<string> ResetPassword(int employeeId, string newPassword)
    {
        try
        {
            await Init();
            if (newPassword.Length < 6)
                return "The password needs at least 6 characters.";
            byte[] salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
            await conn!.ExecuteAsync("UPDATE Employees SET PasswordSalt = ?, PasswordHash = ? WHERE Id = ?",
                Convert.ToBase64String(salt), HashPassword(newPassword, salt), employeeId);
            return "";
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to reset the password. {0}", ex.Message);
            return StatusMessage;
        }
    }

    // ---------- Products (Admin - Products, Edit / Add Product) ----------

    /// <summary>Every product on the menu (available and sold out), in menu order. Deleted products are not listed.</summary>
    public async Task<List<MenuItems>> GetAdminProducts()
    {
        try
        {
            await Init();
            return await conn!.Table<MenuItems>().Where(i => i.IsActive).OrderBy(i => i.SortOrder).ToListAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read products. {0}", ex.Message);
        }
        return new List<MenuItems>();
    }

    public async Task<MenuItems?> GetProduct(int menuItemId)
    {
        try
        {
            await Init();
            return await conn!.Table<MenuItems>().Where(i => i.Id == menuItemId).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read the product. {0}", ex.Message);
        }
        return null;
    }

    /// <summary>A product's option groups with their choices, in order.</summary>
    public async Task<List<ProductGroupEdit>> GetProductGroups(int menuItemId)
    {
        var result = new List<ProductGroupEdit>();
        try
        {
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
            StatusMessage = string.Format("Failed to read the option groups. {0}", ex.Message);
        }
        return result;
    }

    /// <summary>Number of option groups per product id (Products list "3 option groups").</summary>
    public async Task<Dictionary<int, int>> GetGroupCounts()
    {
        var counts = new Dictionary<int, int>();
        try
        {
            await Init();
            foreach (var g in await conn!.Table<MenuOptionGroups>().ToListAsync())
                counts[g.MenuItemId] = counts.GetValueOrDefault(g.MenuItemId) + 1;
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to count option groups. {0}", ex.Message);
        }
        return counts;
    }

    /// <summary>Available / Sold Out toggle. Sold-out products are hidden from the cashier's Home menu.</summary>
    public async Task SetProductAvailable(int menuItemId, bool available)
    {
        try
        {
            await Init();
            await conn!.ExecuteAsync("UPDATE MenuItems SET IsAvailable = ? WHERE Id = ?", available, menuItemId);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to update the product. {0}", ex.Message);
            throw;
        }
    }

    /// <summary>Saves a product and replaces its option groups, in one transaction (Save Changes / Create Product).
    /// item.Id = 0 creates a new product. Returns the product id, or 0 if it failed (see StatusMessage).</summary>
    public async Task<int> SaveProduct(MenuItems item, List<ProductGroupEdit> groups)
    {
        try
        {
            await Init();
            var categories = await conn!.Table<Categories>().ToListAsync();
            var category = categories.FirstOrDefault(c => c.Id == item.CategoryId);
            if (category == null)
            {
                StatusMessage = "Choose a category.";
                return 0;
            }
            if (string.IsNullOrWhiteSpace(item.Name))
            {
                StatusMessage = "Enter the product name.";
                return 0;
            }
            if (item.BasePrice <= 0)
            {
                StatusMessage = "Enter a base price above ₱0.";
                return 0;
            }

            item.Name = item.Name.Trim();
            item.Subtitle = item.Subtitle.Trim();
            if (item.HeroSubtitle == "")
                item.HeroSubtitle = item.Subtitle;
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
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to save the product. {0}", ex.Message);
        }
        return 0;
    }

    /// <summary>Removes a product from the menu. Past orders keep their own copy of its name and price.</summary>
    public async Task DeleteProduct(int menuItemId)
    {
        try
        {
            await Init();
            await conn!.ExecuteAsync("UPDATE MenuItems SET IsActive = 0, IsAvailable = 0 WHERE Id = ?", menuItemId);
            await conn.ExecuteAsync("DELETE FROM ActiveCartItems WHERE MenuItemId = ?", menuItemId);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to delete the product. {0}", ex.Message);
            throw;
        }
    }

    // Allergens are stored as a JSON list in MenuItems.AllergensJson; these keep JSON out of the pages.
    public static List<string> GetAllergens(MenuItems item)
    {
        return JsonSerializer.Deserialize<List<string>>(item.AllergensJson) ?? new List<string>();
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
            await Init();
            string from = fromDate.ToString("yyyy-MM-dd");
            string to = toDate.ToString("yyyy-MM-dd");
            return await conn!.QueryAsync<Orders>(
                "SELECT * FROM Orders WHERE Status = 'Paid' AND CreatedDate >= ? AND CreatedDate <= ? ORDER BY CreatedAt DESC",
                from, to);
        }
        catch (Exception ex)
        {
            StatusMessage = string.Format("Failed to read revenue. {0}", ex.Message);
        }
        return new List<Orders>();
    }
}
