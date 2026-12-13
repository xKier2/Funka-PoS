using System.Text.Json;
using Funka.Models;
using SQLite;

namespace Funka.Data;

internal static class DatabaseSeeder
{
    public static Task SeedAsync(SQLiteAsyncConnection conn)
    {
        return conn.RunInTransactionAsync(tran =>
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

            var categoryIds = new Dictionary<Category, int>();
            var categories = new (Category Cat, string Icon)[]
            {
                (Category.Mains, "food_hot_pot.png"),
                (Category.Dumplings, "food_xiao_long_bao.png"),
                (Category.Desserts, "food_tang_yuan.png"),
                (Category.Beverages, "food_milk_tea.png"),
            };

            for (int sort = 0; sort < categories.Length; sort++)
            {
                var c = categories[sort];
                var row = new Categories
                {
                    Code = c.Cat.ToString().ToLower(),
                    Name = c.Cat.ToString(),
                    IconKey = c.Icon,
                    SortOrder = sort,
                    IsActive = true,
                };
                tran.Insert(row);
                categoryIds[c.Cat] = row.Id;
            }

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
}

