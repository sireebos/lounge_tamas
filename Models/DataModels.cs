using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace RestaurantManager.Models;

public class User
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Name must be between 2 and 100 characters")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Invalid email address")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Password is required")]
    [StringLength(255, MinimumLength = 4, ErrorMessage = "Password must be at least 4 characters")]
    public string Password { get; set; } = "";

    [NotMapped]
    public string PasswordHash
    {
        get => Password;
        set => Password = value;
    }

    [Required(ErrorMessage = "Role is required")]
    public string Role { get; set; } = "staff"; // comma-separated: developer, admin, staff

    public string? Department { get; set; } // kitchen, service, bar, housekeeping, front-desk

    public bool HasRole(string role) =>
        Role?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
             .Any(r => r.Equals(role, StringComparison.OrdinalIgnoreCase)) ?? false;

    [Required(ErrorMessage = "Status is required")]
    public string Status { get; set; } = "active";

    [NotMapped]
    public bool IsActive
    {
        get => Status == "active";
        set => Status = value ? "active" : "inactive";
    }

    public DateTime? CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public List<UserDepartment> UserDepartments { get; set; } = new();
}

public class Waiter
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty; // e.g. "W01", "W02"
    public string Phone { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? CreatedAt { get; set; } = DateTime.Now;

    public override string ToString() => $"{Code} - {Name}";
}

public class Order
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Order number is required")]
    [StringLength(50, MinimumLength = 1, ErrorMessage = "Order number must be 1-50 characters")]
    public string OrderNumber { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Table ID must be positive")]
    public int? TableId { get; set; }

    private string? _tableNumber = string.Empty;
    public string? TableNumber
    {
        get => _tableNumber ?? string.Empty;
        set => _tableNumber = value ?? string.Empty;
    }

    [Range(1, int.MaxValue, ErrorMessage = "User ID must be positive")]
    public int? UserId { get; set; }
    public User? User { get; set; }

    [NotMapped]
    public int? OperatorUserId
    {
        get => UserId;
        set => UserId = value;
    }

    [NotMapped]
    public User? OperatorUser
    {
        get => User;
        set => User = value;
    }

    // Waiter Attribution
    public int? WaiterId { get; set; }

    private string? _waiterName = string.Empty;
    public string? WaiterName
    {
        get => _waiterName ?? string.Empty;
        set => _waiterName = value ?? string.Empty;
    }
    [JsonIgnore]
    public Waiter? Waiter { get; set; }

    private string? _status = "pending";
    [Required(ErrorMessage = "Status is required")]
    public string? Status
    {
        get => _status ?? "pending";
        set => _status = value ?? "pending";
    }

    public string? PaymentMethod { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "Total must be non-negative")]
    public decimal Total { get; set; }

    [NotMapped]
    public decimal Subtotal
    {
        get => Total;
        set => Total = value;
    }

    [NotMapped]
    public decimal Discount { get; set; }

    [StringLength(1000, ErrorMessage = "Notes cannot exceed 1000 characters")]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; } = DateTime.Now;
    public bool IsSynced { get; set; } = false;

    [Required(ErrorMessage = "Order must have items")]
    public List<OrderItem> Items { get; set; } = new();
}

public class OrderItem
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Order ID must be positive")]
    public int OrderId { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Order? Order { get; set; }

    public int? InventoryItemId { get; set; }
    
    [NotMapped]
    public int? MenuItemId { get; set; }

    private string? _itemName;

    [NotMapped]
    public string ItemName
    {
        get => !string.IsNullOrEmpty(_itemName) ? _itemName : (InventoryItem?.Name ?? MenuItem?.Name ?? "");
        set => _itemName = value;
    }

    [NotMapped]
    public string Name => ItemName;

    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1")]
    public int Quantity { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "Price must be non-negative")]
    public decimal Price { get; set; }

    [NotMapped]
    public decimal Total => Price * Quantity;

    [StringLength(500, ErrorMessage = "Notes cannot exceed 500 characters")]
    public string? Notes { get; set; }

    public string? ImagePath { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public InventoryItem? InventoryItem { get; set; }
    
    [NotMapped]
    [JsonIgnore]
    public MenuItem? MenuItem { get; set; }
}

public class MenuItem
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Menu item name is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Menu item name must be 1-100 characters")]
    public string Name { get; set; } = "";

    [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
    public string? Description { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "Price must be non-negative")]
    public decimal Price { get; set; }

    [StringLength(50, ErrorMessage = "Category cannot exceed 50 characters")]
    public string? Category { get; set; }

    [StringLength(50, ErrorMessage = "SubCategory cannot exceed 50 characters")]
    public string? SubCategory { get; set; }

    public int? CategoryId { get; set; }
    [JsonIgnore]
    public Category? CategoryNav { get; set; }

    public int? InventoryItemId { get; set; }
    [JsonIgnore]
    public InventoryItem? InventoryItem { get; set; }

    public bool IsAvailable { get; set; } = true;
    public string ImageEmoji { get; set; } = "🍲";
    public string? ImagePath { get; set; }
    public DateTime? CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; } = DateTime.Now;
}

public class InventoryItem
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Inventory item name is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Item name must be 1-100 characters")]
    public string Name { get; set; } = "";

    [StringLength(500, ErrorMessage = "Description cannot exceed 500 characters")]
    public string? Description { get; set; }

    [StringLength(50, ErrorMessage = "Category cannot exceed 50 characters")]
    public string? Category { get; set; }

    [StringLength(50, ErrorMessage = "SubCategory cannot exceed 50 characters")]
    public string? SubCategory { get; set; }

    public int? CategoryId { get; set; }
    [JsonIgnore]
    public Category? CategoryNav { get; set; }

    public string? ImagePath { get; set; }
    
    private string? _imageEmoji = "🍹";
    public string? ImageEmoji
    {
        get => string.IsNullOrEmpty(_imageEmoji) ? "🍹" : _imageEmoji;
        set => _imageEmoji = value ?? "🍹";
    }

    [Range(0, int.MaxValue, ErrorMessage = "Quantity must be non-negative")]
    public int Quantity { get; set; }

    private string? _unit = "Bottle";
    [StringLength(20, ErrorMessage = "Unit cannot exceed 20 characters")]
    public string? Unit
    {
        get => string.IsNullOrEmpty(_unit) ? "Bottle" : _unit;
        set => _unit = value ?? "Bottle";
    }

    [Range(0, double.MaxValue, ErrorMessage = "Cost price must be non-negative")]
    public decimal CostPrice { get; set; }

    [NotMapped]
    public decimal SellingPrice
    {
        get => CostPrice;
        set => CostPrice = value;
    }

    [Range(0, int.MaxValue, ErrorMessage = "Min level must be non-negative")]
    public int MinLevel { get; set; } = 5;

    [NotMapped]
    public int LowStockThreshold
    {
        get => MinLevel;
        set => MinLevel = value;
    }

    private int? _reorderQuantity = 0;
    [Range(0, int.MaxValue, ErrorMessage = "Reorder quantity must be non-negative")]
    public int ReorderQuantity
    {
        get => _reorderQuantity ?? 0;
        set => _reorderQuantity = value;
    }

    [Display(Name = "Stock Value")]
    public decimal StockValue => Quantity * CostPrice;

    private string? _sku = string.Empty;
    public string? Sku
    {
        get => _sku ?? string.Empty;
        set => _sku = value ?? string.Empty;
    }

    [NotMapped]
    public bool IsLowStock => Quantity <= MinLevel;

    [NotMapped]
    public bool IsOutOfStock => Quantity <= 0;

    public DateTime? CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; } = DateTime.Now;
}

public class InventoryLog
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int QuantityChange { get; set; }
    public string? Reason { get; set; }
    public int? UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public InventoryItem? Item { get; set; }
}

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "🏷";
    public string Color { get; set; } = "#667eea";
    public int SortOrder { get; set; } = 0;

    [NotMapped]
    public int DisplayOrder
    {
        get => SortOrder;
        set => SortOrder = value;
    }

    public int? DepartmentId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public List<SubCategory> SubCategories { get; set; } = new();

    [JsonIgnore]
    public List<CategoryDepartment> CategoryDepartments { get; set; } = new();
}

public class SubCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int CategoryId { get; set; }

    [JsonIgnore]
    public Category? Category { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "🏢";
    public string Color { get; set; } = "#667eea";
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [JsonIgnore]
    public List<UserDepartment> UserDepartments { get; set; } = new();
}

public class UserDepartment
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int DepartmentId { get; set; }

    [JsonIgnore]
    public User? User { get; set; }

    [JsonIgnore]
    public Department? Department { get; set; }
}

public class CategoryDepartment
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public int DepartmentId { get; set; }

    [JsonIgnore]
    public Category? Category { get; set; }

    [JsonIgnore]
    public Department? Department { get; set; }
}

public class SyncLog
{
    public int Id { get; set; }
    public string EntityType { get; set; } = "";
    public int EntityId { get; set; }
    public string Action { get; set; } = "";
    public string? Data { get; set; }
    public bool IsSynced { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class BrandingSettings
{
    public int Id { get; set; }

    private string? _logoEmoji = "🍽️";
    public string? LogoEmoji
    {
        get => string.IsNullOrEmpty(_logoEmoji) ? "🍽️" : _logoEmoji;
        set => _logoEmoji = value ?? "🍽️";
    }

    public string? LogoImagePath { get; set; }

    private string? _businessNameLine1 = "Tamas Lounge";
    public string? BusinessNameLine1
    {
        get => string.IsNullOrEmpty(_businessNameLine1) ? "Tamas Lounge" : _businessNameLine1;
        set => _businessNameLine1 = value ?? "Tamas Lounge";
    }

    private string? _businessNameLine2 = "Lounge & Bar";
    public string? BusinessNameLine2
    {
        get => string.IsNullOrEmpty(_businessNameLine2) ? "Lounge & Bar" : _businessNameLine2;
        set => _businessNameLine2 = value ?? "Lounge & Bar";
    }

    private string? _tagline = "Single Operator • Roaming Waiters POS";
    public string? Tagline
    {
        get => string.IsNullOrEmpty(_tagline) ? "Single Operator • Roaming Waiters POS" : _tagline;
        set => _tagline = value ?? "Single Operator • Roaming Waiters POS";
    }

    private string? _description = "Exclusive Lounge and Nightlife Experience. Powered by Tamas Lounge POS.";
    public string? Description
    {
        get => string.IsNullOrEmpty(_description) ? "Exclusive Lounge and Nightlife Experience. Powered by Tamas Lounge POS." : _description;
        set => _description = value ?? "Exclusive Lounge and Nightlife Experience. Powered by Tamas Lounge POS.";
    }

    private string? _copyrightText = "© 2026 Tamas Lounge";
    public string? CopyrightText
    {
        get => string.IsNullOrEmpty(_copyrightText) ? "© 2026 Tamas Lounge" : _copyrightText;
        set => _copyrightText = value ?? "© 2026 Tamas Lounge";
    }

    private string? _welcomeTitle = "Welcome back";
    public string? WelcomeTitle
    {
        get => string.IsNullOrEmpty(_welcomeTitle) ? "Welcome back" : _welcomeTitle;
        set => _welcomeTitle = value ?? "Welcome back";
    }

    private string? _welcomeSubtitle = "Sign in to your account to continue";
    public string? WelcomeSubtitle
    {
        get => string.IsNullOrEmpty(_welcomeSubtitle) ? "Sign in to your account to continue" : _welcomeSubtitle;
        set => _welcomeSubtitle = value ?? "Sign in to your account to continue";
    }

    private string? _windowTitle = "Tamas Lounge - Point of Sale Platform";
    public string? WindowTitle
    {
        get => string.IsNullOrEmpty(_windowTitle) ? "Tamas Lounge - Point of Sale Platform" : _windowTitle;
        set => _windowTitle = value ?? "Tamas Lounge - Point of Sale Platform";
    }

    private string? _currencySymbol = "₦";
    public string? CurrencySymbol
    {
        get => string.IsNullOrEmpty(_currencySymbol) ? "₦" : _currencySymbol;
        set => _currencySymbol = value ?? "₦";
    }

    private string? _currencyCode = "NGN";
    public string? CurrencyCode
    {
        get => string.IsNullOrEmpty(_currencyCode) ? "NGN" : _currencyCode;
        set => _currencyCode = value ?? "NGN";
    }

    private string? _currencyPosition = "before";
    public string? CurrencyPosition
    {
        get => string.IsNullOrEmpty(_currencyPosition) ? "before" : _currencyPosition;
        set => _currencyPosition = value ?? "before";
    }

    private string? _thousandsSeparator = ",";
    public string? ThousandsSeparator
    {
        get => string.IsNullOrEmpty(_thousandsSeparator) ? "," : _thousandsSeparator;
        set => _thousandsSeparator = value ?? ",";
    }

    private string? _decimalSeparator = ".";
    public string? DecimalSeparator
    {
        get => string.IsNullOrEmpty(_decimalSeparator) ? "." : _decimalSeparator;
        set => _decimalSeparator = value ?? ".";
    }

    private int? _decimalPlaces = 2;
    public int DecimalPlaces
    {
        get => _decimalPlaces ?? 2;
        set => _decimalPlaces = value;
    }

    // Theme card colors (hex, 4 cards x 2 gradient stops)
    private string? _card1Color1 = "#ff5722";
    public string? Card1Color1
    {
        get => string.IsNullOrEmpty(_card1Color1) ? "#ff5722" : _card1Color1;
        set => _card1Color1 = value ?? "#ff5722";
    }

    private string? _card1Color2 = "#e64a19";
    public string? Card1Color2
    {
        get => string.IsNullOrEmpty(_card1Color2) ? "#e64a19" : _card1Color2;
        set => _card1Color2 = value ?? "#e64a19";
    }

    private string? _card2Color1 = "#18181b";
    public string? Card2Color1
    {
        get => string.IsNullOrEmpty(_card2Color1) ? "#18181b" : _card2Color1;
        set => _card2Color1 = value ?? "#18181b";
    }

    private string? _card2Color2 = "#27272a";
    public string? Card2Color2
    {
        get => string.IsNullOrEmpty(_card2Color2) ? "#27272a" : _card2Color2;
        set => _card2Color2 = value ?? "#27272a";
    }

    private string? _card3Color1 = "#10b981";
    public string? Card3Color1
    {
        get => string.IsNullOrEmpty(_card3Color1) ? "#10b981" : _card3Color1;
        set => _card3Color1 = value ?? "#10b981";
    }

    private string? _card3Color2 = "#059669";
    public string? Card3Color2
    {
        get => string.IsNullOrEmpty(_card3Color2) ? "#059669" : _card3Color2;
        set => _card3Color2 = value ?? "#059669";
    }

    private string? _card4Color1 = "#f59e0b";
    public string? Card4Color1
    {
        get => string.IsNullOrEmpty(_card4Color1) ? "#f59e0b" : _card4Color1;
        set => _card4Color1 = value ?? "#f59e0b";
    }

    private string? _card4Color2 = "#d97706";
    public string? Card4Color2
    {
        get => string.IsNullOrEmpty(_card4Color2) ? "#d97706" : _card4Color2;
        set => _card4Color2 = value ?? "#d97706";
    }

    private string? _cardTextColor = "#ffffff";
    public string? CardTextColor
    {
        get => string.IsNullOrEmpty(_cardTextColor) ? "#ffffff" : _cardTextColor;
        set => _cardTextColor = value ?? "#ffffff";
    }

    // Receipt customization - default address: 153 Benin auchi road eyaen quarters
    private string? _receiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507";
    public string? ReceiptHeader
    {
        get => string.IsNullOrEmpty(_receiptHeader) ? "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507" : _receiptHeader;
        set => _receiptHeader = value ?? "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507";
    }

    private string? _receiptFooter = "Thank you for your patronage!\nPlease visit us again.";
    public string? ReceiptFooter
    {
        get => string.IsNullOrEmpty(_receiptFooter) ? "Thank you for your patronage!\nPlease visit us again." : _receiptFooter;
        set => _receiptFooter = value ?? "Thank you for your patronage!\nPlease visit us again.";
    }

    private bool? _printLogoOnReceipt = true;
    public bool PrintLogoOnReceipt
    {
        get => _printLogoOnReceipt ?? true;
        set => _printLogoOnReceipt = value;
    }

    // Developer settings
    private bool? _showDemoLogin = false;
    public bool ShowDemoLogin
    {
        get => _showDemoLogin ?? false;
        set => _showDemoLogin = value;
    }

    private string? _trademarkText = "Built by imax Digital Fusion - 2348033697365";
    public string? TrademarkText
    {
        get => string.IsNullOrEmpty(_trademarkText) ? "Built by imax Digital Fusion - 2348033697365" : _trademarkText;
        set => _trademarkText = value ?? "Built by imax Digital Fusion - 2348033697365";
    }

    private string? _titleBarColor = "#ff5722";
    public string? TitleBarColor
    {
        get => string.IsNullOrEmpty(_titleBarColor) ? "#ff5722" : _titleBarColor;
        set => _titleBarColor = value ?? "#ff5722";
    }

    private string? _titleBarBackgroundColor = "#ffffff";
    public string? TitleBarBackgroundColor
    {
        get => string.IsNullOrEmpty(_titleBarBackgroundColor) ? "#ffffff" : _titleBarBackgroundColor;
        set => _titleBarBackgroundColor = value ?? "#ffffff";
    }

    public const string DefaultGitHubUpdateUrl = "https://api.github.com/repos/sireebos/lounge_tamas/releases/latest";

    private string? _updateCheckUrl = DefaultGitHubUpdateUrl;
    public string? UpdateCheckUrl
    {
        get => string.IsNullOrEmpty(_updateCheckUrl) ? DefaultGitHubUpdateUrl : _updateCheckUrl;
        set => _updateCheckUrl = string.IsNullOrWhiteSpace(value) ? DefaultGitHubUpdateUrl : value.Trim();
    }

    private string? _loginHeroOverlayColor = "#85ff5722";
    public string? LoginHeroOverlayColor
    {
        get => string.IsNullOrEmpty(_loginHeroOverlayColor) ? "#85ff5722" : _loginHeroOverlayColor;
        set => _loginHeroOverlayColor = value ?? "#85ff5722";
    }

    // Login screen text customization
    private string? _loginButtonText = "Sign In";
    public string? LoginButtonText
    {
        get => string.IsNullOrEmpty(_loginButtonText) ? "Sign In" : _loginButtonText;
        set => _loginButtonText = value ?? "Sign In";
    }

    private string? _emailLabel = "EMAIL";
    public string? EmailLabel
    {
        get => string.IsNullOrEmpty(_emailLabel) ? "EMAIL" : _emailLabel;
        set => _emailLabel = value ?? "EMAIL";
    }

    private string? _passwordLabel = "PASSWORD";
    public string? PasswordLabel
    {
        get => string.IsNullOrEmpty(_passwordLabel) ? "PASSWORD" : _passwordLabel;
        set => _passwordLabel = value ?? "PASSWORD";
    }

    private string? _quickLoginTitle = "QUICK LOGIN";
    public string? QuickLoginTitle
    {
        get => string.IsNullOrEmpty(_quickLoginTitle) ? "QUICK LOGIN" : _quickLoginTitle;
        set => _quickLoginTitle = value ?? "QUICK LOGIN";
    }

    private string? _passwordHintText = "Password for all: password";
    public string? PasswordHintText
    {
        get => string.IsNullOrEmpty(_passwordHintText) ? "Password for all: password" : _passwordHintText;
        set => _passwordHintText = value ?? "Password for all: password";
    }

    private string? _featurePill1 = "📋 Orders";
    public string? FeaturePill1
    {
        get => string.IsNullOrEmpty(_featurePill1) ? "📋 Orders" : _featurePill1;
        set => _featurePill1 = value ?? "📋 Orders";
    }

    private string? _featurePill2 = "📦 Inventory";
    public string? FeaturePill2
    {
        get => string.IsNullOrEmpty(_featurePill2) ? "📦 Inventory" : _featurePill2;
        set => _featurePill2 = value ?? "📦 Inventory";
    }

    private string? _featurePill3 = "📊 Reports";
    public string? FeaturePill3
    {
        get => string.IsNullOrEmpty(_featurePill3) ? "📊 Reports" : _featurePill3;
        set => _featurePill3 = value ?? "📊 Reports";
    }

    private string? _featurePillBgColor = "#ffffff10";
    public string? FeaturePillBgColor
    {
        get => string.IsNullOrEmpty(_featurePillBgColor) ? "#ffffff10" : _featurePillBgColor;
        set => _featurePillBgColor = value ?? "#ffffff10";
    }

    private string? _featurePillTextColor = "#b0b0d0";
    public string? FeaturePillTextColor
    {
        get => string.IsNullOrEmpty(_featurePillTextColor) ? "#b0b0d0" : _featurePillTextColor;
        set => _featurePillTextColor = value ?? "#b0b0d0";
    }

    // Order product card size (small, medium, large, xlarge, xxlarge)
    private string? _productCardSize = "medium";
    public string? ProductCardSize
    {
        get => string.IsNullOrEmpty(_productCardSize) ? "medium" : _productCardSize;
        set => _productCardSize = value ?? "medium";
    }

    // Category tab size (small, medium, large, xlarge)
    private string? _categoryTabSize = "medium";
    public string? CategoryTabSize
    {
        get => string.IsNullOrEmpty(_categoryTabSize) ? "medium" : _categoryTabSize;
        set => _categoryTabSize = value ?? "medium";
    }

    private int? _productCardFontSize = 0;
    public int ProductCardFontSize
    {
        get => _productCardFontSize ?? 0;
        set => _productCardFontSize = value;
    }

    private string? _productCardFontWeight = "SemiBold";
    public string? ProductCardFontWeight
    {
        get => string.IsNullOrEmpty(_productCardFontWeight) ? "SemiBold" : _productCardFontWeight;
        set => _productCardFontWeight = value ?? "SemiBold";
    }

    // Enabled payment methods (comma-separated: cash,transfer,pos,cash_transfer,cash_pos)
    private string? _enabledPaymentMethods = "cash,transfer,pos,cash_transfer,cash_pos";
    public string? EnabledPaymentMethods
    {
        get => string.IsNullOrEmpty(_enabledPaymentMethods) ? "cash,transfer,pos,cash_transfer,cash_pos" : _enabledPaymentMethods;
        set => _enabledPaymentMethods = value ?? "cash,transfer,pos,cash_transfer,cash_pos";
    }

    // Sidebar customization
    private string? _sidebarBgColor = "#f8fafc";
    public string? SidebarBgColor
    {
        get => string.IsNullOrEmpty(_sidebarBgColor) ? "#f8fafc" : _sidebarBgColor;
        set => _sidebarBgColor = value ?? "#f8fafc";
    }

    private string? _sidebarTextColor = "#334155";
    public string? SidebarTextColor
    {
        get => string.IsNullOrEmpty(_sidebarTextColor) ? "#334155" : _sidebarTextColor;
        set => _sidebarTextColor = value ?? "#334155";
    }

    public string? SidebarBgImagePath { get; set; }

    private string? _sidebarNavActiveColor = "#ff5722";
    public string? SidebarNavActiveColor
    {
        get => string.IsNullOrEmpty(_sidebarNavActiveColor) ? "#ff5722" : _sidebarNavActiveColor;
        set => _sidebarNavActiveColor = value ?? "#ff5722";
    }

    // Welcome/content area customization
    private string? _welcomeBgColor = "#ffffff";
    public string? WelcomeBgColor
    {
        get => string.IsNullOrEmpty(_welcomeBgColor) ? "#ffffff" : _welcomeBgColor;
        set => _welcomeBgColor = value ?? "#ffffff";
    }

    private string? _welcomeTextColor = "#0f172a";
    public string? WelcomeTextColor
    {
        get => string.IsNullOrEmpty(_welcomeTextColor) ? "#0f172a" : _welcomeTextColor;
        set => _welcomeTextColor = value ?? "#0f172a";
    }

    public string? WelcomeBgImagePath { get; set; }

    private string? _welcomeBgColorOverlay = "#85ff5722";
    public string? WelcomeBgColorOverlay
    {
        get => string.IsNullOrEmpty(_welcomeBgColorOverlay) ? "#85ff5722" : _welcomeBgColorOverlay;
        set => _welcomeBgColorOverlay = value ?? "#85ff5722";
    }

    public DateTime? UpdatedAt { get; set; } = DateTime.Now;

    public string FormatCurrency(decimal amount)
    {
        var formatted = amount.ToString($"N{DecimalPlaces}");
        return CurrencyPosition == "after" ? $"{formatted} {CurrencySymbol}" : $"{CurrencySymbol} {formatted}";
    }
}

public class DailyStockSnapshot
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public int InventoryItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;

    public int OpeningStock { get; set; }       // Stock at start of business day
    public int AddedStock { get; set; }         // Stock received/intake during the day
    public int QuantitySold { get; set; }       // Total units sold across all waiter orders
    public int WastageOrDamage { get; set; }     // Spoilage / damage / returns
    public int ClosingStock { get; set; }       // Opening + Added - Sold - Wastage (Carried over to next day)

    public decimal UnitPrice { get; set; }
    public decimal ExpectedRevenue => QuantitySold * UnitPrice;
    public decimal ActualRevenue { get; set; }
    public decimal Variance => ActualRevenue - ExpectedRevenue;

    public string AuditorNotes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [NotMapped]
    public DateTime RecordedAt
    {
        get => CreatedAt;
        set => CreatedAt = value;
    }
}

public class WaiterDailySummary
{
    public int WaiterId { get; set; }
    public string WaiterName { get; set; } = string.Empty;
    public string WaiterCode { get; set; } = string.Empty;
    public int TotalOrders { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal CashAmount { get; set; }
    public decimal TransferAmount { get; set; }
    public decimal PosAmount { get; set; }
    public List<WaiterItemSold> ItemsSold { get; set; } = new();
}

public class CashierDailySummary
{
    public int CashierId { get; set; }
    public string CashierName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int TotalOrders { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal CashAmount { get; set; }
    public decimal TransferAmount { get; set; }
    public decimal PosAmount { get; set; }
    public List<CashierWaiterBreakdown> WaitersServed { get; set; } = new();
    public List<WaiterItemSold> ItemsSold { get; set; } = new();
}

public class CashierWaiterBreakdown
{
    public int WaiterId { get; set; }
    public string WaiterName { get; set; } = string.Empty;
    public int OrdersCount { get; set; }
    public decimal TotalRevenue { get; set; }
}

public class WaiterItemSold
{
    public string ItemName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal Subtotal { get; set; }
}

public class CartItemModel : INotifyPropertyChanged
{
    private int _quantity = 1;
    public int InventoryItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }

    public int Quantity
    {
        get => _quantity;
        set
        {
            if (_quantity != value)
            {
                _quantity = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Total));
            }
        }
    }

    public decimal Total => Price * Quantity;

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class OrderTabModel : INotifyPropertyChanged
{
    private string _tabId = Guid.NewGuid().ToString("N")[..8];
    private string _tableNumber = "Table 1";
    private int? _waiterId;
    private string _waiterName = "Select Waiter";
    private string _notes = string.Empty;

    public string TabId
    {
        get => _tabId;
        set { _tabId = value; OnPropertyChanged(); }
    }

    public string TableNumber
    {
        get => _tableNumber;
        set { _tableNumber = value; OnPropertyChanged(); OnPropertyChanged(nameof(TabLabel)); }
    }

    public string TabLabel => $"{TableNumber} ({(_waiterName.Length > 10 ? _waiterName[..10] : _waiterName)})";

    public int? WaiterId
    {
        get => _waiterId;
        set
        {
            if (_waiterId != value)
            {
                _waiterId = value;
                OnPropertyChanged();
            }
        }
    }

    public string WaiterName
    {
        get => _waiterName;
        set
        {
            if (_waiterName != value)
            {
                _waiterName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TabLabel));
            }
        }
    }

    public string Notes
    {
        get => _notes;
        set { _notes = value; OnPropertyChanged(); }
    }

    public ObservableCollection<CartItemModel> Items { get; set; } = new();

    public decimal Subtotal => Items.Sum(i => i.Total);
    public decimal Total => Subtotal;

    public event PropertyChangedEventHandler? PropertyChanged;
    public void NotifyTotalsChanged()
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(Total));
    }

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
