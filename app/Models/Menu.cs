namespace Funka.Models;

public enum Category { All, Mains, Dumplings, Desserts, Beverages }

public enum AccentMode { Never, Always, WhenNotDefaultFirst }

public class OptionChoice
{
    public int Id { get; set; }
    public string Label { get; set; }
    public decimal Price { get; set; }
    public string? Summary { get; set; }
    public string? CartLabel { get; set; }

    public OptionChoice(string label, decimal price = 0, string? summary = null, string? cartLabel = null)
    {
        Label = label;
        Price = price;
        Summary = summary;
        CartLabel = cartLabel;
    }

    public string RowText => Summary ?? Label;
}

public class OptionGroup
{
    public string Title { get; set; }
    public string Icon { get; set; }
    public bool IconCoral { get; set; }
    public AccentMode Accent { get; set; }
    public int DefaultIndex { get; set; }
    public List<OptionChoice> Choices { get; set; }

    public OptionGroup(string title, string icon, bool iconCoral, AccentMode accent, int defaultIndex, List<OptionChoice> choices)
    {
        Title = title;
        Icon = icon;
        IconCoral = iconCoral;
        Accent = accent;
        DefaultIndex = defaultIndex;
        Choices = choices;
    }
}

public class Dish
{
    public int DbId { get; set; }
    public string Id { get; set; }
    public string Name { get; set; }
    public string CardSubtitle { get; set; }
    public string HeroSubtitle { get; set; }
    public decimal Price { get; set; }
    public Category Category { get; set; }
    public string Image { get; set; }
    public List<string> Allergens { get; set; }
    public List<OptionGroup> Options { get; set; }

    public Dish(string id, string name, string cardSubtitle, string heroSubtitle, decimal price, Category category,
                string image, List<string> allergens, List<OptionGroup> options)
    {
        Id = id;
        Name = name;
        CardSubtitle = cardSubtitle;
        HeroSubtitle = heroSubtitle;
        Price = price;
        Category = category;
        Image = image;
        Allergens = allergens;
        Options = options;
    }

    public string PriceText => $"₱{Price:0}";
}

public class CartLine
{
    public Dish Item { get; set; }
    public int[] Selected { get; set; }
    public int Quantity { get; set; } = 1;

    public CartLine(Dish item, int[] selected, int quantity)
    {
        Item = item;
        Selected = selected;
        Quantity = quantity;
    }

    public decimal UnitPrice => Item.Price + Item.Options.Select((g, i) => g.Choices[Selected[i]].Price).Sum();
    public decimal Total => UnitPrice * Quantity;

    public string DescriptorText => string.Join(" • ", Item.Options.Select((g, i) =>
    {
        var c = g.Choices[Selected[i]];
        return c.CartLabel ?? StripPrice(c.Label);
    }).Where(s => s.Length > 0));

    static string StripPrice(string label)
    {
        var i = label.IndexOf(" +₱", StringComparison.Ordinal);
        return i < 0 ? label : label[..i];
    }
}

