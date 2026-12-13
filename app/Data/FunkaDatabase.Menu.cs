using System.Text.Json;
using Funka.Models;

namespace Funka.Data;

public partial class FunkaDatabase
{
    public async Task<PosSettings?> GetSettings()
    {
        try
        {
            await Init();
            return await conn!.Table<PosSettings>().Where(s => s.Id == 1).FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read settings. {ex.Message}";
            return null;
        }
    }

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
            StatusMessage = $"Failed to save settings. {ex.Message}";
            throw;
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
            StatusMessage = $"Failed to read categories. {ex.Message}";
            return new List<Categories>();
        }
    }

    public async Task<List<MenuItems>> GetAllProducts()
    {
        try
        {
            await Init();
            return await conn!.Table<MenuItems>().Where(i => i.IsActive).OrderBy(i => i.SortOrder).ToListAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read products. {ex.Message}";
            return new List<MenuItems>();
        }
    }

    public async Task SetProductAvailable(int menuItemId, bool available)
    {
        try
        {
            await Init();
            await conn!.ExecuteAsync("UPDATE MenuItems SET IsAvailable = ? WHERE Id = ?", available, menuItemId);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to update product. {ex.Message}";
            throw;
        }
    }

    public static List<string> GetAllergens(MenuItems item)
    {
        return string.IsNullOrWhiteSpace(item.AllergensJson)
            ? new List<string>()
            : JsonSerializer.Deserialize<List<string>>(item.AllergensJson) ?? new List<string>();
    }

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
                string q = query.Trim();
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
                        continue;

                    var list = rows.Select(c => new OptionChoice(
                        c.Label,
                        c.PriceDelta,
                        c.Summary == "" ? null : c.Summary,
                        c.CartLabel == "" ? null : (c.CartLabel == "-" ? "" : c.CartLabel)) { Id = c.Id }).ToList();

                    int def = Math.Max(0, rows.FindIndex(c => c.IsDefault));
                    Enum.TryParse<AccentMode>(g.AccentMode, true, out AccentMode accent);
                    options.Add(new OptionGroup(g.Name, g.IconKey, g.IconCoral, accent, def, list));
                }

                var catRow = categories.FirstOrDefault(c => c.Id == item.CategoryId);
                Enum.TryParse<Category>(catRow?.Name, true, out Category parsedCategory);

                result.Add(new Dish(
                    item.Name.ToLower().Replace(" ", ""),
                    item.Name,
                    item.Subtitle,
                    item.HeroSubtitle,
                    item.BasePrice,
                    parsedCategory,
                    item.ImageKey,
                    GetAllergens(item),
                    options) { DbId = item.Id });
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to read the menu. {ex.Message}";
        }
        return result;
    }
}

