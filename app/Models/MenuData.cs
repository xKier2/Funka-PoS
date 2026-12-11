namespace Funka.Models;

/// <summary>Menu content transcribed from the Funka Figma file (Home grid, dish Sliders and
/// "Product Option Controls (All Dishes)"). Default indices match each Slider frame.</summary>
public static class MenuData
{
    static OptionChoice C(string label, decimal price = 0, string? summary = null, string? cart = null) => new(label, price, summary, cart);

    static OptionGroup Spicy(int def) => new("Spicy Level", "Flame", true, AccentMode.WhenNotDefaultFirst, def,
        [C("No Spice", cart: ""), C("Mild"), C("Medium"), C("Spicy"), C("Extra Hot")]);

    public static readonly IReadOnlyList<Dish> Items =
    [
        new("hotpot", "Hot Pot", "Spicy Mala / Bone", "Sichuan Spicy Mala Broth", 380, Category.Mains, "food_hot_pot.png",
            ["Soy", "Gluten", "Chili Oil", "Sesame"],
            [
                new("Portion Size", "Utensils", false, AccentMode.Never, 0,
                    [C("Solo (1–2)", cart: "Solo"), C("Sharing +₱180", 180), C("Family +₱320", 320)]),
                Spicy(1),
                new("Extras", "Extras", false, AccentMode.Never, 3,
                    [C("None", cart: ""), C("Beef +₱55", 55, cart: "+Beef"), C("Noodles +₱40", 40, cart: "+Noodles"),
                     C("Both +₱95", 95, "Beef, Noodles +₱95", "+Beef, Noodles")]),
            ]),
        new("dumplings", "Dumplings", "Steamed / Pan-Fried", "Hand-Folded Pork & Chive Jiaozi", 165, Category.Dumplings, "food_dumplings.png",
            ["Gluten", "Soy", "Sesame"],
            [
                new("Cooking Style", "Style", true, AccentMode.Always, 0,
                    [C("Steamed"), C("Pan-Fried"), C("Chili Oil +₱15", 15)]),
                new("Portion Size", "Portion", false, AccentMode.Never, 0,
                    [C("6 pcs"), C("10 pcs +₱85", 85), C("15 pcs +₱165", 165)]),
                new("Dipping Sauce", "Extras", false, AccentMode.Never, 0,
                    [C("Classic Soy"), C("Black Vinegar +₱10", 10), C("Chili Oil +₱15", 15)]),
            ]),
        new("charsiu", "Char Siu", "BBQ Pork Fried Rice", "Honey-Glazed BBQ Pork Fried Rice", 210, Category.Mains, "food_char_siu.png",
            ["Soy", "Gluten", "Egg", "Sesame"],
            [
                new("Portion Size", "Utensils", false, AccentMode.Never, 0,
                    [C("Solo Bowl"), C("Large +₱60", 60), C("Sharing +₱160", 160)]),
                Spicy(0),
                new("Extras", "Extras", false, AccentMode.Never, 0,
                    [C("None", cart: ""), C("Extra Pork +₱65", 65, "Extra Char Siu +₱65", "+Extra Pork"),
                     C("Fried Egg +₱25", 25, cart: "+Fried Egg"), C("Chili Oil +₱15", 15, cart: "+Chili Oil")]),
            ]),
        new("pekingduck", "Peking Duck", "Crispy Roast Platter", "Crispy Glazed Roast Duck Platter", 540, Category.Mains, "food_peking_duck.png",
            ["Soy", "Gluten", "Sesame"],
            [
                new("Portion Size", "Utensils", false, AccentMode.Always, 0,
                    [C("Quarter"), C("Half +₱420", 420), C("Whole +₱880", 880)]),
                new("Serving Style", "Portion", false, AccentMode.Never, 0,
                    [C("Sliced Platter"), C("With Pancakes +₱60", 60)]),
                new("Extras", "Extras", false, AccentMode.Never, 0,
                    [C("None", cart: ""), C("Hoisin +₱25", 25, "Hoisin Sauce +₱25", "+Hoisin"),
                     C("Rice +₱35", 35, "Steamed Rice +₱35", "+Rice"), C("Pancakes +₱60", 60, "Extra Pancakes +₱60", "+Pancakes")]),
            ]),
        new("xiaolongbao", "Xiao Long Bao", "6 pcs Soup Dumplings", "Steamed Pork Soup Dumplings", 195, Category.Dumplings, "food_xiao_long_bao.png",
            ["Gluten", "Soy", "Sesame"],
            [
                new("Filling", "Style", true, AccentMode.Always, 0,
                    [C("Original Pork"), C("Pork & Crab +₱55", 55), C("Spicy Mala +₱30", 30)]),
                new("Portion Size", "Portion", false, AccentMode.Never, 0,
                    [C("6 pcs"), C("10 pcs +₱110", 110)]),
                new("Dipping Sauce", "Extras", false, AccentMode.Never, 0,
                    [C("Ginger Vinegar"), C("Chili Oil +₱15", 15), C("Both +₱15", 15, cart: "Both Sauces")]),
            ]),
        new("tangyuan", "Tang Yuan", "Sweet Ginger Soup", "Glutinous Rice Balls in Ginger Syrup", 125, Category.Desserts, "food_tang_yuan.png",
            ["Sesame", "Peanuts"],
            [
                new("Filling", "Style", true, AccentMode.Always, 0,
                    [C("Black Sesame"), C("Peanut"), C("Assorted")]),
                new("Temperature", "Temp", true, AccentMode.Never, 0,
                    [C("Warm Soup", cart: "Warm"), C("Chilled / Iced", cart: "Iced")]),
                new("Sweetness", "Sugar", true, AccentMode.Never, 0,
                    [C("Regular", cart: ""), C("Less Sweet"), C("Extra Ginger")]),
            ]),
        new("milktea", "Milk Tea", "Pearl Milk Tea", "Classic Taiwanese Pearl Milk Tea", 115, Category.Beverages, "food_milk_tea.png",
            ["Dairy", "Soy"],
            [
                new("Cup Size", "Cup", false, AccentMode.Never, 0,
                    [C("Regular 16oz", summary: "Regular (16oz)", cart: "Regular"), C("Large 22oz +₱25", 25, "Large +₱25", "Large")]),
                new("Sugar Level", "Sugar", true, AccentMode.Always, 1,
                    [C("100%", cart: "100% Sugar"), C("75%", cart: "75% Sugar"), C("50%", cart: "50% Sugar"), C("25%", cart: "25% Sugar"), C("0%", cart: "0% Sugar")]),
                new("Toppings", "Extras", false, AccentMode.Never, 0,
                    [C("Pearls"), C("Pudding +₱20", 20), C("Grass Jelly +₱20", 20), C("No Toppings", cart: "")]),
            ]),
        new("softdrinks", "Soft Drinks", "In Can • 330ml", "Chilled Canned Soda • 330ml", 65, Category.Beverages, "food_soft_drinks.png",
            [],
            [
                new("Flavor", "Cup", false, AccentMode.Always, 0,
                    [C("Coca-Cola"), C("Sprite"), C("Fanta Orange")]),
                new("Serve With", "Temp", true, AccentMode.Never, 0,
                    [C("Chilled Can", cart: ""), C("Cup w/ Ice")]),
            ]),
    ];

    public static IEnumerable<Dish> For(Category c) => c == Category.All ? Items : Items.Where(i => i.Category == c);
}
