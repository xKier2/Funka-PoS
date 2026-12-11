using SQLite;

namespace Funka.Data;

// SQLite tables, one class per table in the Funka database design.
// Columns marked "added" are not in the ER diagram; the Figma screens need them.

public class PosSettings
{
    [PrimaryKey]
    public int Id { get; set; }                 // always 1 (single row)
    public string StoreName { get; set; } = "";
    public string StoreChineseName { get; set; } = "";
    public string TerminalCode { get; set; } = "";
    public string CurrencySymbol { get; set; } = "₱";
    public decimal VatRate { get; set; }        // 0.12
    public bool IsVatInclusive { get; set; }
    public string DefaultOrderType { get; set; } = "Dine-In";
    public bool EnableOrderSound { get; set; }
    public bool AutoOpenReceipt { get; set; }
    public string QrPhImagePath { get; set; } = "";
    public int OrderSequenceCounter { get; set; } // last used order number
    public string UpdatedAt { get; set; } = "";
}

public class Categories
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Unique]
    public string Code { get; set; } = "";      // "mains"
    public string Name { get; set; } = "";      // "Mains"
    public string IconKey { get; set; } = "";   // image for the category circle
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}

public class MenuItems
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int CategoryId { get; set; }         // -> Categories.Id
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";  // card subtitle on Home
    public string HeroSubtitle { get; set; } = ""; // added: subtitle on the dish sheet
    public decimal BasePrice { get; set; }
    public string ImageKey { get; set; } = "";  // "food_hot_pot.png"
    public string AllergensJson { get; set; } = "[]";
    public bool IsAvailable { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}

public class MenuOptionGroups
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int MenuItemId { get; set; }         // -> MenuItems.Id
    public string Name { get; set; } = "";      // "Portion Size"
    public string SelectionMode { get; set; } = "single";
    public string IconKey { get; set; } = "";   // "Utensils"
    public bool IconCoral { get; set; }         // added: icon drawn in coral
    public string AccentMode { get; set; } = "Never"; // added: when the chosen value shows in coral
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
}

public class MenuOptionChoices
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int OptionGroupId { get; set; }      // -> MenuOptionGroups.Id
    public string Label { get; set; } = "";     // chip text
    public decimal PriceDelta { get; set; }
    public string Summary { get; set; } = "";   // added: collapsed-row text ("" = use Label)
    public string CartLabel { get; set; } = ""; // added: cart/receipt text ("-" = leave out, "" = Label without price)
    public bool IsDefault { get; set; }
    public bool IsAvailable { get; set; }
    public int SortOrder { get; set; }
}

public class ActiveCartItems
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int MenuItemId { get; set; }         // -> MenuItems.Id
    public string ItemNameSnapshot { get; set; } = "";
    public string ImageKeySnapshot { get; set; } = "";
    public decimal UnitBasePrice { get; set; }
    public string OptionsSummary { get; set; } = "";      // "Solo • Mild • +Beef, Noodles"
    public string SelectedOptionsJson { get; set; } = "[]"; // chosen MenuOptionChoices ids
    public decimal OptionsPriceDelta { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public string AddedAt { get; set; } = "";

    // For the screens (not stored).
    [Ignore] public decimal UnitPrice => UnitBasePrice + OptionsPriceDelta;
}

public class Orders
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Unique]
    public string OrderNumber { get; set; } = "";  // "#FNK-0001"
    [Unique]
    public string ReceiptCode { get; set; } = "";  // "FNK202612110001"
    public string OrderType { get; set; } = "";    // "Dine-In" / "Takeout"
    public string PaymentMethod { get; set; } = ""; // "QRPh" / "Cash"
    public string Status { get; set; } = "";       // "Paid"
    public int ItemCount { get; set; }
    public string ItemsSummarySnapshot { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal VatRate { get; set; }
    public decimal VatAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountTendered { get; set; }
    public decimal ChangeAmount { get; set; }
    public string PaymentReference { get; set; } = "";
    [Indexed]
    public string CreatedDate { get; set; } = "";  // "2026-12-11"
    public string CreatedAt { get; set; } = "";    // ISO date and time
}

public class OrderItems
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int OrderId { get; set; }            // -> Orders.Id
    public int MenuItemId { get; set; }         // -> MenuItems.Id
    public string ItemNameSnapshot { get; set; } = "";
    public string OptionsSummarySnapshot { get; set; } = "";
    public string SelectedOptionsJson { get; set; } = "[]";
    public decimal UnitPriceSnapshot { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>Result of the "today's sales" query.</summary>
public class SalesSummary
{
    public int OrderCount { get; set; }
    public decimal TotalSales { get; set; }
}

// Added for the Login screen (not in the ER diagram): staff who can sign in at this terminal.
public class Employees
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Unique]
    public string EmployeeCode { get; set; } = "";  // "EMP-0104"
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "Cashier";
    public string PasswordSalt { get; set; } = "";   // Base64
    public string PasswordHash { get; set; } = "";   // Base64 PBKDF2-SHA256; the password itself is never stored
    public bool IsActive { get; set; } = true;
    public string LastSignInAt { get; set; } = "";  // ISO date and time, "" = never
}
