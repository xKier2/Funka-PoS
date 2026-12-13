using SQLite;

namespace Funka.Data;

public class PosSettings
{
    [PrimaryKey]
    public int Id { get; set; }
    public string StoreName { get; set; } = "";
    public string StoreChineseName { get; set; } = "";
    public string TerminalCode { get; set; } = "";
    public string CurrencySymbol { get; set; } = "₱";
    public decimal VatRate { get; set; }
    public bool IsVatInclusive { get; set; }
    public string DefaultOrderType { get; set; } = "Dine-In";
    public bool EnableOrderSound { get; set; }
    public bool AutoOpenReceipt { get; set; }
    public string QrPhImagePath { get; set; } = "";
    public int OrderSequenceCounter { get; set; }
    public string UpdatedAt { get; set; } = "";
}

public class Categories
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Unique]
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string IconKey { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}

public class MenuItems
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string HeroSubtitle { get; set; } = "";
    public decimal BasePrice { get; set; }
    public string ImageKey { get; set; } = "";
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
    public int MenuItemId { get; set; }
    public string Name { get; set; } = "";
    public string SelectionMode { get; set; } = "single";
    public string IconKey { get; set; } = "";
    public bool IconCoral { get; set; }
    public string AccentMode { get; set; } = "Never";
    public bool IsRequired { get; set; }
    public int SortOrder { get; set; }
}

public class MenuOptionChoices
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int OptionGroupId { get; set; }
    public string Label { get; set; } = "";
    public decimal PriceDelta { get; set; }
    public string Summary { get; set; } = "";
    public string CartLabel { get; set; } = "";
    public bool IsDefault { get; set; }
    public bool IsAvailable { get; set; }
    public int SortOrder { get; set; }
}

public class ActiveCartItems
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int MenuItemId { get; set; }
    public string ItemNameSnapshot { get; set; } = "";
    public string ImageKeySnapshot { get; set; } = "";
    public decimal UnitBasePrice { get; set; }
    public string OptionsSummary { get; set; } = "";
    public string SelectedOptionsJson { get; set; } = "[]";
    public decimal OptionsPriceDelta { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
    public string AddedAt { get; set; } = "";

    [Ignore] public decimal UnitPrice => UnitBasePrice + OptionsPriceDelta;
}

public class Orders
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Unique]
    public string OrderNumber { get; set; } = "";
    [Unique]
    public string ReceiptCode { get; set; } = "";
    public string OrderType { get; set; } = "";
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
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
    public string CreatedDate { get; set; } = "";
    public string CreatedAt { get; set; } = "";
}

public class OrderItems
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Indexed]
    public int OrderId { get; set; }
    public int MenuItemId { get; set; }
    public string ItemNameSnapshot { get; set; } = "";
    public string OptionsSummarySnapshot { get; set; } = "";
    public string SelectedOptionsJson { get; set; } = "[]";
    public decimal UnitPriceSnapshot { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

public class SalesSummary
{
    public int OrderCount { get; set; }
    public decimal TotalSales { get; set; }
}

public class Employees
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }
    [Unique]
    public string EmployeeCode { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "Cashier";
    public string PasswordSalt { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public string LastSignInAt { get; set; } = "";
}
