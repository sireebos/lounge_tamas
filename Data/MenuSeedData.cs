using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using RestaurantManager.Models;

namespace RestaurantManager.Data
{
    public static class MenuSeedData
    {
        public static void EnsureDefaultProductImages()
        {
            try
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                var targetDirs = new List<string>
                {
                    Path.Combine(baseDir, "Resources", "Products"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Resources", "Products")
                };

                var imageDefs = new (string fileName, string emoji, string label, Color startColor, Color endColor)[]
                {
                    ("burger.png", "🍔", "Burger & Sandwiches", Color.FromArgb(255, 120, 50), Color.FromArgb(220, 60, 20)),
                    ("shawarma.png", "🌯", "Shawarma & Wraps", Color.FromArgb(245, 158, 11), Color.FromArgb(217, 119, 6)),
                    ("noodles.png", "🍜", "Noodles & Pasta", Color.FromArgb(239, 68, 68), Color.FromArgb(185, 28, 28)),
                    ("rice.png", "🍚", "Jollof & Special Rice", Color.FromArgb(234, 88, 12), Color.FromArgb(194, 65, 12)),
                    ("soup.png", "🍲", "African Soups & Native", Color.FromArgb(22, 163, 74), Color.FromArgb(21, 128, 61)),
                    ("drink.png", "🍹", "Chilled Drinks & Juices", Color.FromArgb(14, 165, 233), Color.FromArgb(2, 132, 199)),
                    ("wine.png", "🍾", "Champagne & Fine Wine", Color.FromArgb(147, 51, 234), Color.FromArgb(107, 33, 168)),
                    ("grill.png", "🍗", "Proteins, Fish & Bole", Color.FromArgb(225, 29, 72), Color.FromArgb(159, 18, 57)),
                    ("pastry.png", "🥧", "Pastries & Sides", Color.FromArgb(217, 119, 6), Color.FromArgb(180, 83, 9)),
                    ("food_general.png", "🍽️", "Fine Dining", Color.FromArgb(79, 70, 229), Color.FromArgb(67, 56, 202))
                };

                foreach (var dir in targetDirs)
                {
                    try
                    {
                        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                        foreach (var def in imageDefs)
                        {
                            var filePath = Path.Combine(dir, def.fileName);
                            if (File.Exists(filePath) && new FileInfo(filePath).Length > 100) continue;

                            using var bmp = new Bitmap(400, 260);
                            using var g = Graphics.FromImage(bmp);
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

                            var rect = new Rectangle(0, 0, 400, 260);
                            using (var brush = new LinearGradientBrush(rect, def.startColor, def.endColor, 45f))
                            {
                                g.FillRectangle(brush, rect);
                            }

                            using (var circleBrush = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
                            {
                                g.FillEllipse(circleBrush, -40, -40, 220, 220);
                                g.FillEllipse(circleBrush, 240, 90, 200, 200);
                            }

                            using (var emojiFont = new Font("Segoe UI Emoji", 52, FontStyle.Regular, GraphicsUnit.Pixel))
                            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            {
                                g.DrawString(def.emoji, emojiFont, Brushes.White, new RectangleF(0, 35, 400, 90), sf);
                            }

                            using (var badgeBrush = new SolidBrush(Color.FromArgb(50, 0, 0, 0)))
                            {
                                g.FillRectangle(badgeBrush, 0, 195, 400, 65);
                            }
                            using (var textFont = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel))
                            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                            {
                                g.DrawString(def.label, textFont, Brushes.White, new RectangleF(0, 195, 400, 65), sf);
                            }

                            bmp.Save(filePath, ImageFormat.Png);
                        }
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static readonly Dictionary<string, string> _catalogImageMap = new(StringComparer.OrdinalIgnoreCase);
        private static bool _catalogMapInitialized;

        public static void InitCatalogImageMap()
        {
            if (_catalogMapInitialized) return;
            try
            {
                var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string[] searchPaths = new[]
                {
                    Path.Combine(baseDir, "Resources", "Products", "catalog_items.json"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Resources", "Products", "catalog_items.json"),
                    @"C:\Users\Kb Computers\Documents\augment-projects\tamas_loungs\Resources\Products\catalog_items.json"
                };

                foreach (var p in searchPaths)
                {
                    if (File.Exists(p))
                    {
                        var json = File.ReadAllText(p);
                        using var doc = System.Text.Json.JsonDocument.Parse(json);
                        foreach (var el in doc.RootElement.EnumerateArray())
                        {
                            if (el.TryGetProperty("Title", out var titleProp) && el.TryGetProperty("LocalImagePath", out var pathProp))
                            {
                                var title = titleProp.GetString();
                                var path = pathProp.GetString();
                                if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(path))
                                {
                                    _catalogImageMap[title.Trim()] = path.Replace('\\', '/');
                                }
                            }
                        }
                        _catalogMapInitialized = true;
                        break;
                    }
                }
            }
            catch { }
        }

        public static string ResolveItemImagePath(string name, string? category, string? subCategory = null)
        {
            InitCatalogImageMap();
            if (string.IsNullOrWhiteSpace(name)) return "Resources/Products/food_general.png";

            var cleanName = name.Trim();
            if (_catalogImageMap.TryGetValue(cleanName, out var exactPath))
            {
                return exactPath;
            }

            foreach (var kvp in _catalogImageMap)
            {
                if (cleanName.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase) || kvp.Key.Contains(cleanName, StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            var combined = $"{cleanName} {category} {subCategory}".ToLowerInvariant();

            if (combined.Contains("burger")) return "Resources/Products/burger.png";
            if (combined.Contains("shawarma") || combined.Contains("wrap")) return "Resources/Products/shawarma.png";
            if (combined.Contains("noodle") || combined.Contains("spaghetti") || combined.Contains("pasta") || combined.Contains("indomie")) return "Resources/Products/noodles.png";
            if (combined.Contains("rice") || combined.Contains("jollof")) return "Resources/Products/rice.png";
            if (combined.Contains("soup") || combined.Contains("swallow") || combined.Contains("egusi") || combined.Contains("eba") || combined.Contains("semo") || combined.Contains("poundo")) return "Resources/Products/soup.png";
            if (combined.Contains("wine") || combined.Contains("rose") || combined.Contains("tequila") || combined.Contains("vodka") || combined.Contains("vsop") || combined.Contains("whisky") || combined.Contains("brandy") || combined.Contains("champagne") || combined.Contains("honey") || combined.Contains("bullet")) return "Resources/Products/wine.png";
            if (combined.Contains("beer") || combined.Contains("drink") || combined.Contains("coke") || combined.Contains("fanta") || combined.Contains("malt") || combined.Contains("bitter") || combined.Contains("heineken") || combined.Contains("water") || combined.Contains("juice")) return "Resources/Products/drink.png";
            if (combined.Contains("barbecue") || combined.Contains("fish") || combined.Contains("chicken") || combined.Contains("turkey") || combined.Contains("beef") || combined.Contains("grill") || combined.Contains("bole") || combined.Contains("gizzard") || combined.Contains("croaker")) return "Resources/Products/grill.png";
            if (combined.Contains("pastr") || combined.Contains("pie") || combined.Contains("cake") || combined.Contains("bread") || combined.Contains("doughnut") || combined.Contains("roll") || combined.Contains("popcorn")) return "Resources/Products/pastry.png";

            return "Resources/Products/food_general.png";
        }

        public static void EnsureItemImages(RestaurantDbContext dbContext)
        {
            try
            {
                InitCatalogImageMap();
                bool modified = false;

                var invItems = dbContext.InventoryItems.ToList();
                foreach (var item in invItems)
                {
                    var resolved = ResolveItemImagePath(item.Name, item.Category, item.SubCategory);
                    if (!string.IsNullOrEmpty(resolved) && (string.IsNullOrEmpty(item.ImagePath) || !File.Exists(item.ImagePath) || item.ImagePath.Contains("food_general") || _catalogImageMap.ContainsKey(item.Name.Trim())))
                    {
                        if (item.ImagePath != resolved)
                        {
                            item.ImagePath = resolved;
                            modified = true;
                        }
                    }
                }

                var menuItems = dbContext.MenuItems.ToList();
                foreach (var item in menuItems)
                {
                    var resolved = ResolveItemImagePath(item.Name, item.Category, item.SubCategory);
                    if (!string.IsNullOrEmpty(resolved) && (string.IsNullOrEmpty(item.ImagePath) || !File.Exists(item.ImagePath) || item.ImagePath.Contains("food_general") || _catalogImageMap.ContainsKey(item.Name.Trim())))
                    {
                        if (item.ImagePath != resolved)
                        {
                            item.ImagePath = resolved;
                            modified = true;
                        }
                    }
                }

                if (modified)
                {
                    dbContext.SaveChanges();
                }
            }
            catch { }
        }

        public static void SeedDefaultClientBranding(RestaurantDbContext dbContext)
        {
            var settings = dbContext.BrandingSettings.FirstOrDefault();
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var defaultLogoPath = Path.Combine(baseDir, "Resources", "logo.png");
            var defaultHeroPath = Path.Combine(baseDir, "Resources", "lounge_hero.png");

            if (settings == null)
            {
                settings = new BrandingSettings
                {
                    WindowTitle = "Tamas Lounge - Point of Sale Platform",
                    BusinessNameLine1 = "Tamas Lounge",
                    BusinessNameLine2 = "Lounge & Bar",
                    LogoEmoji = "🍽️",
                    LogoImagePath = File.Exists(defaultLogoPath) ? defaultLogoPath : "pack://application:,,,/Resources/logo.png",
                    WelcomeBgImagePath = File.Exists(defaultHeroPath) ? defaultHeroPath : "pack://application:,,,/Resources/lounge_hero.png",
                    SidebarBgColor = "#ffffff",
                    TitleBarColor = "#ff5722",
                    Card1Color1 = "#ff5722",
                    Card1Color2 = "#e64a19",
                    Card2Color1 = "#18181b",
                    Card2Color2 = "#27272a",
                    Card3Color1 = "#10b981",
                    Card3Color2 = "#059669",
                    Card4Color1 = "#f59e0b",
                    Card4Color2 = "#d97706",
                    ReceiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507",
                    ReceiptFooter = "Thank you for your patronage!\nPlease visit us again.",
                    TrademarkText = "Built by imax Digital Fusion - 2348033697365",
                    CurrencySymbol = "₦",
                    ShowDemoLogin = false,
                    UpdatedAt = DateTime.Now
                };
                dbContext.BrandingSettings.Add(settings);
                dbContext.SaveChanges();
            }
            else
            {
                // Align existing database theme with the Order Window terracotta & charcoal palette
                bool modified = false;
                if (settings.BusinessNameLine1 != "Tamas Lounge")
                {
                    settings.BusinessNameLine1 = "Tamas Lounge";
                    settings.BusinessNameLine2 = "Lounge & Bar";
                    settings.WindowTitle = "Tamas Lounge - Point of Sale Platform";
                    modified = true;
                }
                if (string.IsNullOrWhiteSpace(settings.ReceiptHeader) ||
                    settings.ReceiptHeader.Contains("AIRPORT ROAD") ||
                    settings.ReceiptHeader.Contains("Victoria Island") ||
                    !settings.ReceiptHeader.Contains("153 Benin auchi road"))
                {
                    settings.ReceiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507";
                    modified = true;
                }
                if (settings.ShowDemoLogin)
                {
                    settings.ShowDemoLogin = false;
                    modified = true;
                }
                if (settings.TrademarkText != "Built by imax Digital Fusion - 2348033697365")
                {
                    settings.TrademarkText = "Built by imax Digital Fusion - 2348033697365";
                    modified = true;
                }
                if (settings.TitleBarColor != "#ff5722")
                {
                    settings.TitleBarColor = "#ff5722";
                    modified = true;
                }
                if (settings.Card1Color1 != "#ff5722" || settings.Card2Color1 != "#18181b" || settings.Card4Color1 != "#f59e0b")
                {
                    settings.Card1Color1 = "#ff5722";
                    settings.Card1Color2 = "#e64a19";
                    settings.Card2Color1 = "#18181b";
                    settings.Card2Color2 = "#27272a";
                    settings.Card3Color1 = "#10b981";
                    settings.Card3Color2 = "#059669";
                    settings.Card4Color1 = "#f59e0b";
                    settings.Card4Color2 = "#d97706";
                    modified = true;
                }
                if (modified)
                {
                    settings.UpdatedAt = DateTime.Now;
                    dbContext.SaveChanges();
                }
            }
        }

        public static void SeedInitialData(RestaurantDbContext dbContext)
        {
            // 1. Seed Users (dev@tamas.com and admin@tamas.com only)
            if (!dbContext.Users.Any())
            {
                var adminUser = new User
                {
                    Name = "Administrator",
                    Email = "admin@tamas.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("password"),
                    Role = "admin",
                    IsActive = true,
                    Department = "Lounge",
                    CreatedAt = DateTime.Now.AddDays(-30)
                };

                var devUser = new User
                {
                    Name = "Developer",
                    Email = "dev@tamas.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("@June41988"),
                    Role = "developer",
                    IsActive = true,
                    Department = "Lounge",
                    CreatedAt = DateTime.Now.AddDays(-30)
                };

                dbContext.Users.AddRange(adminUser, devUser);
                dbContext.SaveChanges();
            }

            // 2. Seed Waiters W01-W06 (Centralized Operator + Roaming Waiter model)
            if (!dbContext.Waiters.Any())
            {
                var waiters = new List<Waiter>
                {
                    new Waiter { Name = "Chidi Okafor", Code = "W01", Phone = "+234 803 123 4567", IsActive = true, CreatedAt = DateTime.Now.AddDays(-30) },
                    new Waiter { Name = "Amina Yusuf", Code = "W02", Phone = "+234 802 987 6543", IsActive = true, CreatedAt = DateTime.Now.AddDays(-30) },
                    new Waiter { Name = "Tunde Bakare", Code = "W03", Phone = "+234 814 555 7890", IsActive = true, CreatedAt = DateTime.Now.AddDays(-25) },
                    new Waiter { Name = "Ngozi Eze", Code = "W04", Phone = "+234 809 333 1122", IsActive = true, CreatedAt = DateTime.Now.AddDays(-20) },
                    new Waiter { Name = "Ibrahim Bello", Code = "W05", Phone = "+234 705 444 6677", IsActive = true, CreatedAt = DateTime.Now.AddDays(-15) },
                    new Waiter { Name = "Blessing Adeyemi", Code = "W06", Phone = "+234 818 222 9900", IsActive = true, CreatedAt = DateTime.Now.AddDays(-10) }
                };
                dbContext.Waiters.AddRange(waiters);
                dbContext.SaveChanges();
            }

            // 3. Seed Departments & Categories (Default Department is Lounge)
            if (!dbContext.Departments.Any())
            {
                var deptLounge = new Department { Name = "Lounge", Description = "Tama's Palace Lounge Experience" };
                dbContext.Departments.Add(deptLounge);
                dbContext.SaveChanges();

                var catLounge = new Category { Name = "Lounge", Icon = "??", DisplayOrder = 1, DepartmentId = deptLounge.Id };
                dbContext.Categories.Add(catLounge);
                dbContext.SaveChanges();
                var inventoryList = new List<InventoryItem>();
                int idx = 1;
                inventoryList.Add(new InventoryItem { Name = "Martel Vs", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 48000m, SellingPrice = 80000m });
                inventoryList.Add(new InventoryItem { Name = "Hennessy Vs", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 54000m, SellingPrice = 90000m });
                inventoryList.Add(new InventoryItem { Name = "Jameson Black", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 36000m, SellingPrice = 60000m });
                inventoryList.Add(new InventoryItem { Name = "Jameson Green", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 21000m, SellingPrice = 35000m });
                inventoryList.Add(new InventoryItem { Name = "Beliare Rose", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 54000m, SellingPrice = 90000m });
                inventoryList.Add(new InventoryItem { Name = "Andre Rose", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 12000m, SellingPrice = 20000m });
                inventoryList.Add(new InventoryItem { Name = "Martini Rose", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 12000m, SellingPrice = 20000m });
                inventoryList.Add(new InventoryItem { Name = "Four Cousins", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 9000m, SellingPrice = 15000m });
                inventoryList.Add(new InventoryItem { Name = "Red Label", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 15000m, SellingPrice = 25000m });
                inventoryList.Add(new InventoryItem { Name = "Carlo rossi", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 9000m, SellingPrice = 15000m });
                inventoryList.Add(new InventoryItem { Name = "Small Exotic", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "5 alive (B)", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Monster", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Dubic Malt", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 600m, SellingPrice = 1000m });
                inventoryList.Add(new InventoryItem { Name = "Lacoco", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Vital milk", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Double Black", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Heineken", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "33 Export", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Goldberg", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Guinness Stout", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Water", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 300m, SellingPrice = 500m });
                inventoryList.Add(new InventoryItem { Name = "Valleta", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Big Hollandia", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Small Hollandia", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Predator", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 600m, SellingPrice = 1000m });
                inventoryList.Add(new InventoryItem { Name = "Farouz", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Black Bullet", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Origin Bitters", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Action Bitters", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Big Exotic", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Odogwu Bitter", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 900m, SellingPrice = 1500m });
                inventoryList.Add(new InventoryItem { Name = "Coke", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 600m, SellingPrice = 1000m });
                inventoryList.Add(new InventoryItem { Name = "Fanta", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 600m, SellingPrice = 1000m });
                inventoryList.Add(new InventoryItem { Name = "Guiness Malt", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 600m, SellingPrice = 1000m });
                inventoryList.Add(new InventoryItem { Name = "Blue Bullet", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1500m, SellingPrice = 2500m });
                inventoryList.Add(new InventoryItem { Name = "Shots", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Small Ice", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1620m, SellingPrice = 2700m });
                inventoryList.Add(new InventoryItem { Name = "Medium Ice", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 2100m, SellingPrice = 3500m });
                inventoryList.Add(new InventoryItem { Name = "Frosty Bite Ice", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 3000m, SellingPrice = 5000m });
                inventoryList.Add(new InventoryItem { Name = "Desperado", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Big coal", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bag", Quantity = 100, LowStockThreshold = 10, CostPrice = 1200m, SellingPrice = 2000m });
                inventoryList.Add(new InventoryItem { Name = "Small coal", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bag", Quantity = 100, LowStockThreshold = 10, CostPrice = 600m, SellingPrice = 1000m });
                inventoryList.Add(new InventoryItem { Name = "Pure heaven", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Agor wine", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 9000m, SellingPrice = 15000m });
                inventoryList.Add(new InventoryItem { Name = "Camimo", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 21000m, SellingPrice = 35000m });
                inventoryList.Add(new InventoryItem { Name = "Omelca Tequila", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 30000m, SellingPrice = 50000m });
                inventoryList.Add(new InventoryItem { Name = "Small Gordon's", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Big Gordon's", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Plate", Quantity = 100, LowStockThreshold = 10, CostPrice = 4200m, SellingPrice = 7000m });
                inventoryList.Add(new InventoryItem { Name = "Small Smirnoff Vodka", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Big Smirnoff Vodka", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 4200m, SellingPrice = 7000m });
                inventoryList.Add(new InventoryItem { Name = "Chivita", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                inventoryList.Add(new InventoryItem { Name = "Small Shisha", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Pot", Quantity = 100, LowStockThreshold = 10, CostPrice = 4200m, SellingPrice = 7000m });
                inventoryList.Add(new InventoryItem { Name = "Big Shisha", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Pot", Quantity = 100, LowStockThreshold = 10, CostPrice = 9000m, SellingPrice = 15000m });
                inventoryList.Add(new InventoryItem { Name = "Laughing Gas", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Cylinder", Quantity = 100, LowStockThreshold = 10, CostPrice = 48000m, SellingPrice = 80000m });
                inventoryList.Add(new InventoryItem { Name = "Milk shake", Sku = "INV-" + (idx++).ToString("D4"), CategoryId = catLounge.Id, Unit = "Bottle", Quantity = 100, LowStockThreshold = 10, CostPrice = 1800m, SellingPrice = 3000m });
                dbContext.InventoryItems.AddRange(inventoryList);
                dbContext.SaveChanges();

                var menuList = new List<MenuItem>();
                menuList.Add(new MenuItem { Name = "Martel Vs", Description = "Authentic specialty at Tama's Palace", Price = 80000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[0].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Hennessy Vs", Description = "Authentic specialty at Tama's Palace", Price = 90000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[1].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Jameson Black", Description = "Authentic specialty at Tama's Palace", Price = 60000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[2].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Jameson Green", Description = "Authentic specialty at Tama's Palace", Price = 35000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[3].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Beliare Rose", Description = "Authentic specialty at Tama's Palace", Price = 90000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[4].Id, IsAvailable = true, ImageEmoji = "🍷" });
                menuList.Add(new MenuItem { Name = "Andre Rose", Description = "Authentic specialty at Tama's Palace", Price = 20000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[5].Id, IsAvailable = true, ImageEmoji = "🍷" });
                menuList.Add(new MenuItem { Name = "Martini Rose", Description = "Authentic specialty at Tama's Palace", Price = 20000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[6].Id, IsAvailable = true, ImageEmoji = "🍷" });
                menuList.Add(new MenuItem { Name = "Four Cousins", Description = "Authentic specialty at Tama's Palace", Price = 15000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[7].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Red Label", Description = "Authentic specialty at Tama's Palace", Price = 25000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[8].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Carlo rossi", Description = "Authentic specialty at Tama's Palace", Price = 15000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[9].Id, IsAvailable = true, ImageEmoji = "🍷" });
                menuList.Add(new MenuItem { Name = "Small Exotic", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[10].Id, IsAvailable = true, ImageEmoji = "🥤" });
                menuList.Add(new MenuItem { Name = "5 alive (B)", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[11].Id, IsAvailable = true, ImageEmoji = "🥤" });
                menuList.Add(new MenuItem { Name = "Monster", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[12].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Dubic Malt", Description = "Authentic specialty at Tama's Palace", Price = 1000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[13].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Lacoco", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[14].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Vital milk", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[15].Id, IsAvailable = true, ImageEmoji = "🥤" });
                menuList.Add(new MenuItem { Name = "Double Black", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[16].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Heineken", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[17].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "33 Export", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[18].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "Goldberg", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[19].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "Guinness Stout", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[20].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "Water", Description = "Authentic specialty at Tama's Palace", Price = 500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[21].Id, IsAvailable = true, ImageEmoji = "💧" });
                menuList.Add(new MenuItem { Name = "Valleta", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[22].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Big Hollandia", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[23].Id, IsAvailable = true, ImageEmoji = "🥤" });
                menuList.Add(new MenuItem { Name = "Small Hollandia", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[24].Id, IsAvailable = true, ImageEmoji = "🥤" });
                menuList.Add(new MenuItem { Name = "Predator", Description = "Authentic specialty at Tama's Palace", Price = 1000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[25].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Farouz", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[26].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Black Bullet", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[27].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Origin Bitters", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[28].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "Action Bitters", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[29].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "Big Exotic", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[30].Id, IsAvailable = true, ImageEmoji = "🥤" });
                menuList.Add(new MenuItem { Name = "Odogwu Bitter", Description = "Authentic specialty at Tama's Palace", Price = 1500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[31].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Coke", Description = "Authentic specialty at Tama's Palace", Price = 1000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[32].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Fanta", Description = "Authentic specialty at Tama's Palace", Price = 1000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[33].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Guiness Malt", Description = "Authentic specialty at Tama's Palace", Price = 1000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[34].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Blue Bullet", Description = "Authentic specialty at Tama's Palace", Price = 2500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[35].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Shots", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[36].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Small Ice", Description = "Authentic specialty at Tama's Palace", Price = 2700m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[37].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Medium Ice", Description = "Authentic specialty at Tama's Palace", Price = 3500m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[38].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Frosty Bite Ice", Description = "Authentic specialty at Tama's Palace", Price = 5000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[39].Id, IsAvailable = true, ImageEmoji = "🍨" });
                menuList.Add(new MenuItem { Name = "Desperado", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[40].Id, IsAvailable = true, ImageEmoji = "🍺" });
                menuList.Add(new MenuItem { Name = "Big coal", Description = "Authentic specialty at Tama's Palace", Price = 2000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[41].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Small coal", Description = "Authentic specialty at Tama's Palace", Price = 1000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[42].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Pure heaven", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[43].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Agor wine", Description = "Authentic specialty at Tama's Palace", Price = 15000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[44].Id, IsAvailable = true, ImageEmoji = "🍷" });
                menuList.Add(new MenuItem { Name = "Camimo", Description = "Authentic specialty at Tama's Palace", Price = 35000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[45].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Omelca Tequila", Description = "Authentic specialty at Tama's Palace", Price = 50000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[46].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Small Gordon's", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[47].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Big Gordon's", Description = "Authentic specialty at Tama's Palace", Price = 7000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[48].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Small Smirnoff Vodka", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[49].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Big Smirnoff Vodka", Description = "Authentic specialty at Tama's Palace", Price = 7000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[50].Id, IsAvailable = true, ImageEmoji = "🥃" });
                menuList.Add(new MenuItem { Name = "Chivita", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[51].Id, IsAvailable = true, ImageEmoji = "🍽️" });
                menuList.Add(new MenuItem { Name = "Small Shisha", Description = "Authentic specialty at Tama's Palace", Price = 7000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[52].Id, IsAvailable = true, ImageEmoji = "💨" });
                menuList.Add(new MenuItem { Name = "Big Shisha", Description = "Authentic specialty at Tama's Palace", Price = 15000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[53].Id, IsAvailable = true, ImageEmoji = "💨" });
                menuList.Add(new MenuItem { Name = "Laughing Gas", Description = "Authentic specialty at Tama's Palace", Price = 80000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[54].Id, IsAvailable = true, ImageEmoji = "💨" });
                menuList.Add(new MenuItem { Name = "Milk shake", Description = "Authentic specialty at Tama's Palace", Price = 3000m, CategoryId = catLounge.Id, InventoryItemId = inventoryList[55].Id, IsAvailable = true, ImageEmoji = "🥤" });
                dbContext.MenuItems.AddRange(menuList);
                dbContext.SaveChanges();

                // 5. Seed initial completed orders with roaming waiter attributions
                var waitersList = dbContext.Waiters.ToList();
                var admin = dbContext.Users.First();

                if (waitersList.Count >= 2 && inventoryList.Count >= 20)
                {
                    var order1 = new Order
                    {
                        OrderNumber = "ORD-20261114-001",
                        TableNumber = "Table 4",
                        OperatorUserId = admin.Id,
                        WaiterId = waitersList[0].Id,
                        WaiterName = waitersList[0].Name,
                        Status = "completed",
                        PaymentMethod = "pos",
                        Subtotal = 83500m,
                        Total = 83500m,
                        CreatedAt = DateTime.Today.AddHours(12).AddMinutes(30),
                        Items = new List<OrderItem>
                        {
                            new OrderItem { InventoryItemId = inventoryList[0].Id, ItemName = inventoryList[0].Name, Quantity = 1, Price = inventoryList[0].SellingPrice },
                            new OrderItem { InventoryItemId = inventoryList[21].Id, ItemName = inventoryList[21].Name, Quantity = 1, Price = inventoryList[21].SellingPrice },
                            new OrderItem { InventoryItemId = inventoryList[31].Id, ItemName = inventoryList[31].Name, Quantity = 1, Price = inventoryList[31].SellingPrice }
                        }
                    };

                    var order2 = new Order
                    {
                        OrderNumber = "ORD-20261114-002",
                        TableNumber = "VIP Lounge 2",
                        OperatorUserId = admin.Id,
                        WaiterId = waitersList[1].Id,
                        WaiterName = waitersList[1].Name,
                        Status = "completed",
                        PaymentMethod = "cash",
                        Subtotal = 4500m,
                        Total = 4500m,
                        CreatedAt = DateTime.Today.AddHours(13).AddMinutes(15),
                        Items = new List<OrderItem>
                        {
                            new OrderItem { InventoryItemId = inventoryList[18].Id, ItemName = inventoryList[18].Name, Quantity = 2, Price = inventoryList[18].SellingPrice },
                            new OrderItem { InventoryItemId = inventoryList[19].Id, ItemName = inventoryList[19].Name, Quantity = 1, Price = inventoryList[19].SellingPrice }
                        }
                    };

                    dbContext.Orders.AddRange(order1, order2);
                    dbContext.SaveChanges();
                }
            }
        }

    public static string GetSubCategoryForItem(string name)
    {
        var n = (name ?? "").ToLowerInvariant();
        if (n.Contains("ice")) return "Ice";
        if (n.Contains("shisha") || n.Contains("coal") || n.Contains("laughing gas")) return "Shisha & Extras";
        if (n.Contains("martel") || n.Contains("hennessy")) return "Cognac & Brandy";
        if (n.Contains("jameson") || n.Contains("red label") || n.Contains("double black")) return "Whiskey";
        if (n.Contains("beliare") || n.Contains("andre") || n.Contains("martini") || n.Contains("four cousins") || n.Contains("carlo") || n.Contains("agor") || n.Contains("valleta")) return "Wine & Champagne";
        if (n.Contains("tequila") || n.Contains("omelca") || n.Contains("camimo") || n.Contains("smirnoff") || n.Contains("vodka") || n.Contains("shots")) return "Spirits & Vodka";
        if (n.Contains("bitter") || n.Contains("gordon")) return "Bitters & Gin";
        if (n.Contains("heineken") || n.Contains("33 export") || n.Contains("goldberg") || n.Contains("guinness") || n.Contains("desperado") || n.Contains("malt")) return "Beer & Malt";
        if (n.Contains("water")) return "Water";
        if (n.Contains("monster") || n.Contains("predator") || n.Contains("bullet")) return "Energy Drinks";
        return "Soft Drinks & Juices";
    }

    public static MenuItem[] GetMenuItems()
    {
        return new[]
        {
            new MenuItem { Name = "Martel Vs", Category = "Lounge", Price = 80000m, IsAvailable = true },
            new MenuItem { Name = "Hennessy Vs", Category = "Lounge", Price = 90000m, IsAvailable = true },
            new MenuItem { Name = "Jameson Black", Category = "Lounge", Price = 60000m, IsAvailable = true },
            new MenuItem { Name = "Jameson Green", Category = "Lounge", Price = 35000m, IsAvailable = true },
            new MenuItem { Name = "Beliare Rose", Category = "Lounge", Price = 90000m, IsAvailable = true },
            new MenuItem { Name = "Andre Rose", Category = "Lounge", Price = 20000m, IsAvailable = true },
            new MenuItem { Name = "Martini Rose", Category = "Lounge", Price = 20000m, IsAvailable = true },
            new MenuItem { Name = "Four Cousins", Category = "Lounge", Price = 15000m, IsAvailable = true },
            new MenuItem { Name = "Red Label", Category = "Lounge", Price = 25000m, IsAvailable = true },
            new MenuItem { Name = "Carlo rossi", Category = "Lounge", Price = 15000m, IsAvailable = true },
            new MenuItem { Name = "Small Exotic", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "5 alive (B)", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Monster", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Dubic Malt", Category = "Lounge", Price = 1000m, IsAvailable = true },
            new MenuItem { Name = "Lacoco", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Vital milk", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Double Black", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Heineken", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "33 Export", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Goldberg", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Guinness Stout", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Water", Category = "Lounge", Price = 500m, IsAvailable = true },
            new MenuItem { Name = "Valleta", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Big Hollandia", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Small Hollandia", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Predator", Category = "Lounge", Price = 1000m, IsAvailable = true },
            new MenuItem { Name = "Farouz", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Black Bullet", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Origin Bitters", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Action Bitters", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Big Exotic", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Odogwu Bitter", Category = "Lounge", Price = 1500m, IsAvailable = true },
            new MenuItem { Name = "Coke", Category = "Lounge", Price = 1000m, IsAvailable = true },
            new MenuItem { Name = "Fanta", Category = "Lounge", Price = 1000m, IsAvailable = true },
            new MenuItem { Name = "Guiness Malt", Category = "Lounge", Price = 1000m, IsAvailable = true },
            new MenuItem { Name = "Blue Bullet", Category = "Lounge", Price = 2500m, IsAvailable = true },
            new MenuItem { Name = "Shots", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Small Ice", Category = "Lounge", Price = 2700m, IsAvailable = true },
            new MenuItem { Name = "Medium Ice", Category = "Lounge", Price = 3500m, IsAvailable = true },
            new MenuItem { Name = "Frosty Bite Ice", Category = "Lounge", Price = 5000m, IsAvailable = true },
            new MenuItem { Name = "Desperado", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Big coal", Category = "Lounge", Price = 2000m, IsAvailable = true },
            new MenuItem { Name = "Small coal", Category = "Lounge", Price = 1000m, IsAvailable = true },
            new MenuItem { Name = "Pure heaven", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Agor wine", Category = "Lounge", Price = 15000m, IsAvailable = true },
            new MenuItem { Name = "Camimo", Category = "Lounge", Price = 35000m, IsAvailable = true },
            new MenuItem { Name = "Omelca Tequila", Category = "Lounge", Price = 50000m, IsAvailable = true },
            new MenuItem { Name = "Small Gordon's", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Big Gordon's", Category = "Lounge", Price = 7000m, IsAvailable = true },
            new MenuItem { Name = "Small Smirnoff Vodka", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Big Smirnoff Vodka", Category = "Lounge", Price = 7000m, IsAvailable = true },
            new MenuItem { Name = "Chivita", Category = "Lounge", Price = 3000m, IsAvailable = true },
            new MenuItem { Name = "Small Shisha", Category = "Lounge", Price = 7000m, IsAvailable = true },
            new MenuItem { Name = "Big Shisha", Category = "Lounge", Price = 15000m, IsAvailable = true },
            new MenuItem { Name = "Laughing Gas", Category = "Lounge", Price = 80000m, IsAvailable = true },
            new MenuItem { Name = "Milk shake", Category = "Lounge", Price = 3000m, IsAvailable = true },
        };
    }

    public static InventoryItem[] GetInventoryItems()
    {
        return new[]
        {
            new InventoryItem { Name = "Martel Vs", Category = "Lounge", CostPrice = 80000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Hennessy Vs", Category = "Lounge", CostPrice = 90000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Jameson Black", Category = "Lounge", CostPrice = 60000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Jameson Green", Category = "Lounge", CostPrice = 35000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Beliare Rose", Category = "Lounge", CostPrice = 90000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Andre Rose", Category = "Lounge", CostPrice = 20000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Martini Rose", Category = "Lounge", CostPrice = 20000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Four Cousins", Category = "Lounge", CostPrice = 15000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Red Label", Category = "Lounge", CostPrice = 25000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Carlo rossi", Category = "Lounge", CostPrice = 15000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small Exotic", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "5 alive (B)", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Monster", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Dubic Malt", Category = "Lounge", CostPrice = 1000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Lacoco", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Vital milk", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Double Black", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Heineken", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "33 Export", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Goldberg", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Guinness Stout", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Water", Category = "Lounge", CostPrice = 500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Valleta", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Big Hollandia", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small Hollandia", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Predator", Category = "Lounge", CostPrice = 1000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Farouz", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Black Bullet", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Origin Bitters", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Action Bitters", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Big Exotic", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Odogwu Bitter", Category = "Lounge", CostPrice = 1500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Coke", Category = "Lounge", CostPrice = 1000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Fanta", Category = "Lounge", CostPrice = 1000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Guiness Malt", Category = "Lounge", CostPrice = 1000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Blue Bullet", Category = "Lounge", CostPrice = 2500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Shots", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small Ice", Category = "Lounge", CostPrice = 2700m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Medium Ice", Category = "Lounge", CostPrice = 3500m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Frosty Bite Ice", Category = "Lounge", CostPrice = 5000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Desperado", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Big coal", Category = "Lounge", CostPrice = 2000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small coal", Category = "Lounge", CostPrice = 1000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Pure heaven", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Agor wine", Category = "Lounge", CostPrice = 15000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Camimo", Category = "Lounge", CostPrice = 35000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Omelca Tequila", Category = "Lounge", CostPrice = 50000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small Gordon's", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Big Gordon's", Category = "Lounge", CostPrice = 7000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small Smirnoff Vodka", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Big Smirnoff Vodka", Category = "Lounge", CostPrice = 7000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Chivita", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Small Shisha", Category = "Lounge", CostPrice = 7000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Big Shisha", Category = "Lounge", CostPrice = 15000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Laughing Gas", Category = "Lounge", CostPrice = 80000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
            new InventoryItem { Name = "Milk shake", Category = "Lounge", CostPrice = 3000m, Quantity = 100, Unit = "pcs", MinLevel = 10, ReorderQuantity = 50 },
        };
    }
}
}
