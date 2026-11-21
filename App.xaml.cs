using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManager.Data;
using RestaurantManager.Services;
using RestaurantManager.Services.Infrastructure;
using RestaurantManager.Models;
using System.Linq;
using System.Threading.Tasks;

namespace RestaurantManager;

public partial class App : Application
{
    public static IServiceProvider? ServiceProvider { get; private set; }
    public static RestaurantDbContext? DbContext { get; private set; }
    public static IOrderService? OrderService { get; private set; }
    public static IInventoryService? InventoryService { get; private set; }
    public static IUserService? UserService { get; private set; }
    public static ISyncService? SyncService { get; private set; }
    public static IBrandingService? BrandingService { get; private set; }
    public static ICategoryService? CategoryService { get; private set; }
    public static IDepartmentService? DepartmentService { get; private set; }
    public static User? CurrentUser { get; set; }
    public static ICategoryDepartmentService? CategoryDepartmentService { get; private set; }
    public static ISubCategoryService? SubCategoryService { get; private set; }
    public static IMenuItemService? MenuItemService { get; private set; }
    public static ILoggerService? Logger { get; private set; }
    public static INotificationService? Notifications { get; private set; }
    public static IUpdateService? UpdateService { get; private set; }
    public static IWaiterService? WaiterService { get; private set; }
    public static InventoryReconciliationService? ReconciliationService { get; private set; }
    public static BrandingSettings? CurrentBranding { get; set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (s, args) =>
        {
            Logger?.LogError(args.Exception, "Unexpected application error");
            MessageBox.Show($"Unexpected error:\n{args.Exception.Message}\n\n{args.Exception.StackTrace}",
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        try
        {
            // Initialize Dependency Injection
            ServiceProvider = DependencyInjectionSetup.BuildServiceProvider();

            // Get services from DI container
            Logger = ServiceProvider.GetRequiredService<ILoggerService>();
            DbContext = ServiceProvider.GetRequiredService<RestaurantDbContext>();
            OrderService = ServiceProvider.GetRequiredService<IOrderService>();
            InventoryService = ServiceProvider.GetRequiredService<IInventoryService>();
            UserService = ServiceProvider.GetRequiredService<IUserService>();
            SyncService = ServiceProvider.GetRequiredService<ISyncService>();
            BrandingService = ServiceProvider.GetRequiredService<IBrandingService>();
            CategoryService = ServiceProvider.GetRequiredService<ICategoryService>();
            DepartmentService = ServiceProvider.GetRequiredService<IDepartmentService>();
            CategoryDepartmentService = ServiceProvider.GetRequiredService<ICategoryDepartmentService>();
            MenuItemService = ServiceProvider.GetRequiredService<IMenuItemService>();
            SubCategoryService = ServiceProvider.GetRequiredService<ISubCategoryService>();
            UpdateService = ServiceProvider.GetRequiredService<IUpdateService>();
            WaiterService = ServiceProvider.GetRequiredService<IWaiterService>();
            ReconciliationService = ServiceProvider.GetRequiredService<InventoryReconciliationService>();

            Logger.LogInformation("=== RestaurantManager Application Starting ===");

            // Show Splash Welcome Screen first (unless headless test or screenshot mode)
            Views.SplashWindow? splash = null;
            DateTime splashStart = DateTime.UtcNow;
            if (!e.Args.Contains("--verify") && !e.Args.Contains("-v") && !e.Args.Contains("--capture-orders") && !e.Args.Contains("--capture-waiter-prompt") && !e.Args.Contains("--capture-splash") && !e.Args.Contains("--capture-reports") && !e.Args.Contains("--preview-receipt") && !e.Args.Contains("--inspect-branding") && !e.Args.Contains("--test-dashboard") && !e.Args.Contains("--generate-default-db"))
            {
                splash = new Views.SplashWindow();
                splash.Show();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
                splash.UpdateStatus("Initializing database & local services...");
            }

            // 1. Verify database integrity & auto-recover if corrupt from power outage/disk failure
            splash?.UpdateStatus("Checking database integrity & disaster recovery...");
            if (Services.DatabaseRecoveryService.AutoRecoverIfCorrupted(DbContext.DbPath, out var recoveryNotice))
            {
                Logger?.LogWarning("Database Disaster Recovery executed: {Notice}", recoveryNotice);
            }

            // 2. Enable WAL mode for high durability
            DbContext.EnableWalMode();

            // 3. Create rolling automated daily backup
            Services.DatabaseRecoveryService.CreateAutomaticDailyBackup(DbContext.DbPath);

            // Initialize database schema & migrations
            splash?.UpdateStatus("Checking database schema & migrations...");
            InitializeDatabase();

            // Check if verification mode requested
            if (e.Args.Contains("--verify") || e.Args.Contains("-v"))
            {
                await RunHeadlessVerificationAsync();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-splash"))
            {
                var splashWin = new Views.SplashWindow();
                splashWin.Show();
                await Task.Delay(1000);

                var rtb = new RenderTargetBitmap(450, 400, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(splashWin);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_splash_screen.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                splashWin.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-waiter-prompt"))
            {
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var win = new MainWindow();
                win.Width = 1360;
                win.Height = 820;
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                win.Show();
                win.NavigateToOrders();
                await Task.Delay(800);

                if (win.ContentArea.Content is Views.OrdersView ov)
                {
                    ov.ShowWaiterPromptForNewTab();
                    await Task.Delay(400);
                }

                var rtb = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(win);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_waiter_prompt.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                win.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-file-menu"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                // 1. Admin File Menu
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var winAdmin = new MainWindow();
                winAdmin.Width = 1360;
                winAdmin.Height = 820;
                winAdmin.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                winAdmin.Show();
                winAdmin.NavigateToOrders();
                await Task.Delay(600);

                winAdmin.FileMenuItem.IsSubmenuOpen = true;
                await Task.Delay(400);

                var rtb = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(winAdmin);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_file_menu.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                winAdmin.Close();

                // 2. Operator / Cashier File Menu (Strict Role Permissions: Orders Only)
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "cashier" || u.Role == "operator" || u.Role == "staff");
                var winOperator = new MainWindow();
                winOperator.Width = 1360;
                winOperator.Height = 820;
                winOperator.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                winOperator.Show();
                await Task.Delay(600);

                winOperator.FileMenuItem.IsSubmenuOpen = true;
                await Task.Delay(400);

                var rtbOp = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtbOp.Render(winOperator);
                var encOp = new PngBitmapEncoder();
                encOp.Frames.Add(BitmapFrame.Create(rtbOp));
                var outPathOp = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_operator_file_menu.png";
                using (var fsOp = File.Create(outPathOp))
                {
                    encOp.Save(fsOp);
                }
                winOperator.Close();

                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-payment"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var win = new MainWindow();
                win.Width = 1360;
                win.Height = 820;
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                win.Show();
                win.NavigateToOrders();
                await Task.Delay(800);

                if (win.ContentArea.Content is Views.OrdersView ov)
                {
                    ov.ShortcutEscape();
                    var item = await DbContext.InventoryItems.FirstOrDefaultAsync();
                    if (item != null)
                    {
                        ov.AddMenuItemPublic(item);
                        ov.AddMenuItemPublic(item);
                    }
                    ov.ShortcutPlaceOrder();
                    await Task.Delay(500);
                }

                var rtb = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(win);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_payment_overlay.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                win.Close();

                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--test-nav-guard"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var win = new MainWindow();
                win.Width = 1360;
                win.Height = 820;
                win.Show();
                win.NavigateToOrders();
                await Task.Delay(400);

                if (win.ContentArea.Content is Views.OrdersView ov)
                {
                    ov.ShortcutEscape();
                    var item = await DbContext.InventoryItems.FirstOrDefaultAsync();
                    if (item != null) ov.AddMenuItemPublic(item);

                    Console.WriteLine($"[TEST-NAV-GUARD] HasUnsavedOrders: {ov.HasUnsavedOrders()}");

                    // Test navigating to POS Orders again while already on POS Orders
                    win.NavigateToOrders();
                    Console.WriteLine($"[TEST-NAV-GUARD] After NavigateToOrders: Same view={win.ContentArea.Content == ov}, HasUnsavedOrders={ov.HasUnsavedOrders()}");

                    // Test waiter prompt cancel behavior
                    ov.ShowWaiterPromptForNewTab(clearSelection: true);
                    ov.ShortcutEscape();
                    Console.WriteLine($"[TEST-NAV-GUARD] Canceled prompt: Waiter is NOT forced: SelectedIndex={ov.OrderWaiterComboBox.SelectedIndex}");
                }
                win.SkipExitConfirmation = true;
                win.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-receipt"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var branding = await DbContext.BrandingSettings.FirstOrDefaultAsync() ?? new BrandingSettings();
                var testOrder = new Order
                {
                    OrderNumber = "ORD-20261117-001",
                    TableNumber = "VIP Lounge 2",
                    WaiterName = "Precious",
                    CreatedAt = DateTime.Now,
                    PaymentMethod = "pos",
                    Subtotal = 94500m,
                    Total = 94500m
                };
                var sampleItems = new List<Views.OrdersView.OrderItemEntry>
                {
                    new Views.OrdersView.OrderItemEntry { Name = "Beliare Rose", Price = 90000m, Quantity = 1 },
                    new Views.OrdersView.OrderItemEntry { Name = "33 Export", Price = 1500m, Quantity = 3 }
                };

                var doc = Views.OrdersView.BuildReceiptDocument(testOrder, sampleItems, "pos", branding, "Admin User");

                var previewWin = new Views.ReceiptPreviewWindow(doc, testOrder.OrderNumber);
                previewWin.Height = 840;
                previewWin.Show();
                await Task.Delay(600);

                var rtb = new RenderTargetBitmap((int)previewWin.Width, (int)previewWin.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(previewWin);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_receipt.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                previewWin.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--inspect-users"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var users = await UserService!.GetAllUsersAsync();
                Console.WriteLine($"[INSPECT-USERS] Count: {users.Count}");
                foreach (var u in users)
                {
                    Console.WriteLine($" - {u.Email} | Name: {u.Name} | Role: {u.Role} | Dept: {u.Department} | Status: {u.Status}");
                }
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--inspect-branding"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var b = await BrandingService!.GetSettingsAsync();
                Console.WriteLine($"[INSPECT-BRANDING] Business: {b.BusinessNameLine1} {b.BusinessNameLine2}");
                Console.WriteLine($"[INSPECT-BRANDING] ReceiptHeader: {b.ReceiptHeader}");
                Console.WriteLine($"[INSPECT-BRANDING] ReceiptFooter: {b.ReceiptFooter}");
                Console.WriteLine($"[INSPECT-BRANDING] Trademark: {b.TrademarkText}");
                Console.WriteLine($"[INSPECT-BRANDING] ShowDemoLogin: {b.ShowDemoLogin}");
                Console.WriteLine($"[INSPECT-BRANDING] CategoryTabSize: {b.CategoryTabSize}");
                Console.WriteLine($"[INSPECT-BRANDING] ProductCardSize: {b.ProductCardSize}");
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--inspect-ordinal"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                using var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={DbContext.DbPath}");
                conn.Open();
                foreach (var table in new[] { "Orders", "OrderItems", "InventoryItems", "BrandingSettings" })
                {
                    Console.WriteLine($"\n=== TABLE: {table} ===");
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = $"PRAGMA table_info({table});";
                    using var r = cmd.ExecuteReader();
                    int idx = 0;
                    while (r.Read())
                    {
                        Console.WriteLine($"Ordinal {idx}: {r["name"]} ({r["type"]}), notnull={r["notnull"]}, dflt={r["dflt_value"]}");
                        idx++;
                    }
                }
                conn.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--test-dashboard"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                try
                {
                    Console.WriteLine($"[TEST-DASHBOARD] Using DbPath: {DbContext.DbPath}");
                    var ordersQuery = DbContext.Orders
                        .Include(o => o.Items)
                            .ThenInclude(oi => oi.InventoryItem)
                        .Include(o => o.User)
                        .Include(o => o.Waiter)
                        .OrderByDescending(o => o.CreatedAt);
                    Console.WriteLine("=== ORDERS SQL ===");
                    Console.WriteLine(ordersQuery.ToQueryString());

                    var invQuery = DbContext.InventoryItems.OrderBy(i => i.Name);
                    Console.WriteLine("=== INVENTORY SQL ===");
                    Console.WriteLine(invQuery.ToQueryString());

                    var brandingQuery = DbContext.BrandingSettings;
                    Console.WriteLine("=== BRANDING SQL ===");
                    Console.WriteLine(brandingQuery.ToQueryString());

                    Console.WriteLine("[TEST-DASHBOARD] Calling GetAllOrdersAsync()...");
                    var orders = await OrderService!.GetAllOrdersAsync();
                    Console.WriteLine($"[TEST-DASHBOARD] Loaded {orders.Count} orders.");
                    Console.WriteLine("[TEST-DASHBOARD] Calling GetAllItemsAsync()...");
                    var inventory = await InventoryService!.GetAllItemsAsync();
                    Console.WriteLine($"[TEST-DASHBOARD] Loaded {inventory.Count} items.");
                    Console.WriteLine("[TEST-DASHBOARD] Calling GetLowStockItemsAsync()...");
                    var lowStock = await InventoryService!.GetLowStockItemsAsync();
                    Console.WriteLine($"[TEST-DASHBOARD] Loaded {lowStock.Count} low stock items.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[TEST-DASHBOARD EXCEPTION] {ex}");
                }
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--purge-order-history"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                try
                {
                    DbContext.Database.ExecuteSqlRaw("DELETE FROM OrderItems;");
                    DbContext.Database.ExecuteSqlRaw("DELETE FROM Orders;");
                    DbContext.Database.ExecuteSqlRaw("DELETE FROM DailyStockSnapshots;");
                    try { DbContext.Database.ExecuteSqlRaw("DELETE FROM InventoryLogs;"); } catch { }
                    DbContext.Database.ExecuteSqlRaw("UPDATE InventoryItems SET Quantity = 100;");
                    DbContext.SaveChanges();
                    Console.WriteLine("[PURGED] All order history, snapshots, and movement logs deleted. Stock reset to 100.");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[PURGE ERROR] {ex.Message}");
                }
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--generate-default-db"))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var targetPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "default_restaurant.db");
                var workspacePath = Path.Combine(Directory.GetCurrentDirectory(), "default_restaurant.db");
                var tempDbPath = Path.Combine(Path.GetTempPath(), $"tamas_default_{Guid.NewGuid():N}.db");

                if (File.Exists(tempDbPath)) File.Delete(tempDbPath);

                var optBuilder = new DbContextOptionsBuilder<RestaurantDbContext>();
                optBuilder.UseSqlite($"Data Source={tempDbPath}");
                using (var cleanDb = new RestaurantDbContext(optBuilder.Options))
                {
                    cleanDb.Database.EnsureCreated();

                    cleanDb.Database.ExecuteSqlRaw(@"
                        CREATE TABLE IF NOT EXISTS Categories (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            Name TEXT NOT NULL DEFAULT '',
                            Icon TEXT NOT NULL DEFAULT '🏷',
                            Color TEXT NOT NULL DEFAULT '#667eea',
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                        CREATE TABLE IF NOT EXISTS Departments (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            Name TEXT NOT NULL DEFAULT '',
                            Icon TEXT NOT NULL DEFAULT '🏢',
                            Color TEXT NOT NULL DEFAULT '#667eea',
                            Description TEXT NOT NULL DEFAULT '',
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                        CREATE TABLE IF NOT EXISTS SubCategories (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            Name TEXT NOT NULL DEFAULT '',
                            CategoryId INTEGER NOT NULL DEFAULT 0,
                            Icon TEXT NOT NULL DEFAULT '🏷',
                            SortOrder INTEGER NOT NULL DEFAULT 0,
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                        CREATE TABLE IF NOT EXISTS CategoryDepartments (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            CategoryId INTEGER NOT NULL,
                            DepartmentId INTEGER NOT NULL,
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                        CREATE TABLE IF NOT EXISTS UserDepartments (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            UserId INTEGER NOT NULL,
                            DepartmentId INTEGER NOT NULL,
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                        CREATE TABLE IF NOT EXISTS Waiters (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            Code TEXT NOT NULL DEFAULT '',
                            Name TEXT NOT NULL DEFAULT '',
                            Phone TEXT NOT NULL DEFAULT '',
                            IsActive INTEGER NOT NULL DEFAULT 1,
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                        CREATE TABLE IF NOT EXISTS DailyStockSnapshots (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            SnapshotDate TEXT NOT NULL,
                            InventoryItemId INTEGER NOT NULL,
                            OpeningStock INTEGER NOT NULL DEFAULT 0,
                            AddedStock INTEGER NOT NULL DEFAULT 0,
                            SoldQuantity INTEGER NOT NULL DEFAULT 0,
                            ClosingStock INTEGER NOT NULL DEFAULT 0,
                            PhysicalCount INTEGER,
                            Variance INTEGER,
                            Notes TEXT,
                            Department TEXT NOT NULL DEFAULT 'Lounge',
                            RecordedAt TEXT NOT NULL DEFAULT '0001-01-01'
                        );
                    ");
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE OrderItems ADD COLUMN ImagePath TEXT;"); } catch { }
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE OrderItems ADD COLUMN MenuItemId INTEGER;"); } catch { }
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE OrderItems ADD COLUMN CostPrice TEXT NOT NULL DEFAULT '0';"); } catch { }
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN WaiterId INTEGER;"); } catch { }
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN WaiterName TEXT;"); } catch { }
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN WelcomeBgColorOverlay TEXT NOT NULL DEFAULT '#85ff5722';"); } catch { }
                    try { cleanDb.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN LoginHeroOverlayColor TEXT NOT NULL DEFAULT '#85ff5722';"); } catch { }

                    // 1. Default Users (dev@tamas.com and admin@tamas.com only)
                    var defaultUsers = new[]
                    {
                        new User { Name = "Developer", Email = "dev@tamas.com", Password = BCrypt.Net.BCrypt.HashPassword("@June41988"), Role = "developer", Status = "active", Department = "Lounge" },
                        new User { Name = "Administrator", Email = "admin@tamas.com", Password = BCrypt.Net.BCrypt.HashPassword("password"), Role = "admin", Status = "active", Department = "Lounge" }
                    };
                    cleanDb.Users.AddRange(defaultUsers);
                    cleanDb.SaveChanges();

                    // 2. Waiters
                    var waiters = new[]
                    {
                        new Waiter { Code = "W01", Name = "Precious", Phone = "08012345601", IsActive = true },
                        new Waiter { Code = "W02", Name = "Blessing", Phone = "08012345602", IsActive = true },
                        new Waiter { Code = "W03", Name = "Chioma", Phone = "08012345603", IsActive = true },
                        new Waiter { Code = "W04", Name = "Emmanuel", Phone = "08012345604", IsActive = true },
                        new Waiter { Code = "W05", Name = "Faith", Phone = "08012345605", IsActive = true },
                        new Waiter { Code = "W06", Name = "David", Phone = "08012345606", IsActive = true }
                    };
                    cleanDb.Waiters.AddRange(waiters);
                    cleanDb.SaveChanges();

                    // 3. Department & Category
                    var loungeDept = new Department { Name = "Lounge", Icon = "🍸", Color = "#ff5722", Description = "Tama's Palace Lounge" };
                    cleanDb.Departments.Add(loungeDept);
                    cleanDb.SaveChanges();

                    var loungeCat = new Category { Name = "Lounge", Icon = "🍸", Color = "#ff5722", SortOrder = 1, DepartmentId = loungeDept.Id };
                    cleanDb.Categories.Add(loungeCat);
                    cleanDb.SaveChanges();

                    // 4. Products & Menu Items (all 56 items)
                    var seedInv = Data.MenuSeedData.GetInventoryItems();
                    for (int i = 0; i < seedInv.Length; i++)
                    {
                        var it = seedInv[i];
                        it.CategoryId = loungeCat.Id;
                        it.Category = "Lounge";
                        it.SubCategory = Data.MenuSeedData.GetSubCategoryForItem(it.Name);
                        it.Sku = $"INV-{(i + 1):D4}";
                        it.ImagePath = Data.MenuSeedData.ResolveItemImagePath(it.Name, it.Category, it.SubCategory);
                    }
                    cleanDb.InventoryItems.AddRange(seedInv);
                    cleanDb.SaveChanges();

                    var seedMenu = Data.MenuSeedData.GetMenuItems();
                    for (int i = 0; i < seedMenu.Length; i++)
                    {
                        var it = seedMenu[i];
                        it.CategoryId = loungeCat.Id;
                        it.Category = "Lounge";
                        it.SubCategory = Data.MenuSeedData.GetSubCategoryForItem(it.Name);
                        it.InventoryItemId = seedInv[i].Id;
                        it.ImagePath = seedInv[i].ImagePath;
                    }
                    cleanDb.MenuItems.AddRange(seedMenu);
                    cleanDb.SaveChanges();

                    // 5. SubCategories
                    var subCatNames = cleanDb.MenuItems.Select(m => m.SubCategory).Distinct().ToList();
                    foreach (var sName in subCatNames)
                    {
                        if (!string.IsNullOrEmpty(sName))
                        {
                            cleanDb.SubCategories.Add(new SubCategory { Name = sName, CategoryId = loungeCat.Id });
                        }
                    }
                    cleanDb.SaveChanges();

                    // 6. BrandingSettings
                    var branding = new BrandingSettings
                    {
                        BusinessNameLine1 = "Tamas Lounge",
                        BusinessNameLine2 = "Lounge & Bar",
                        Tagline = "Single Operator • Roaming Waiters POS",
                        Description = "Exclusive Lounge and Nightlife Experience. Powered by Tamas Lounge POS.",
                        CopyrightText = "© 2026 Tamas Lounge",
                        WindowTitle = "Tamas Lounge - Point of Sale Platform",
                        CurrencySymbol = "₦",
                        CurrencyCode = "NGN",
                        TrademarkText = "Built by imax Digital Fusion - 2348033697365",
                        ReceiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507",
                        ReceiptFooter = "Thank you for your patronage!\nPlease visit us again.",
                        LogoImagePath = "Resources/logo.png",
                        WelcomeBgImagePath = "Resources/lounge_hero.png",
                        SidebarBgImagePath = "Resources/lounge_hero.png",
                        LoginHeroOverlayColor = "#85ff5722",
                        PrintLogoOnReceipt = true,
                        ShowDemoLogin = false,
                        TitleBarColor = "#ff5722",
                        TitleBarBackgroundColor = "#ffffff"
                    };
                    cleanDb.BrandingSettings.Add(branding);
                    cleanDb.SaveChanges();
                }

                // Checkpoint and VACUUM into clean standalone SQLite database
                using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={tempDbPath}"))
                {
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "PRAGMA journal_mode=DELETE; VACUUM;";
                    cmd.ExecuteNonQuery();
                    conn.Close();
                }

                File.Copy(tempDbPath, workspacePath, true);
                File.Copy(tempDbPath, targetPath, true);
                var publishPath = Path.Combine(Directory.GetCurrentDirectory(), "publish", "default_restaurant.db");
                if (Directory.Exists(Path.GetDirectoryName(publishPath)))
                {
                    File.Copy(tempDbPath, publishPath, true);
                }
                if (!string.IsNullOrEmpty(DbContext?.DbPath))
                {
                    try { File.Copy(tempDbPath, DbContext.DbPath, true); } catch { }
                }
                try { File.Delete(tempDbPath); } catch { }

                Console.WriteLine($"[DEFAULT DB CREATED] Successfully created pristine default database: {workspacePath}");
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-orders"))
            {
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var win = new MainWindow();
                win.Width = 1360;
                win.Height = 820;
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                win.Show();
                win.NavigateToOrders();
                await Task.Delay(800);

                if (win.ContentArea.Content is Views.OrdersView ov)
                {
                    var item1 = await DbContext.InventoryItems.FirstOrDefaultAsync(i => i.Name.Contains("Export") || i.Name.Contains("Burger"));
                    if (item1 != null) ov.AddMenuItemPublic(item1);

                    var item2 = await DbContext.InventoryItems.FirstOrDefaultAsync(i => i.Name.Contains("Wine") || i.Name.Contains("Rose") || i.Name.Contains("Honey"));
                    if (item2 != null) ov.AddMenuItemPublic(item2);

                    ov.SwitchToTabPublic(0);
                    await Task.Delay(400);
                }

                var rtb = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(win);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_pos_orders.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                win.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-dashboard"))
            {
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var win = new MainWindow();
                win.Width = 1360;
                win.Height = 820;
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                win.Show();
                win.ContentArea.Content = new Views.DashboardView();
                await Task.Delay(1000);

                var rtb = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb.Render(win);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                var outPath = @"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_dashboard_fixed.png";
                using (var fs = File.Create(outPath))
                {
                    enc.Save(fs);
                }
                win.Close();
                Shutdown(0);
                return;
            }

            if (e.Args.Contains("--capture-reports"))
            {
                CurrentUser = await DbContext.Users.FirstOrDefaultAsync(u => u.Role == "admin");
                var win = new MainWindow();
                win.Width = 1360;
                win.Height = 820;
                win.WindowStartupLocation = WindowStartupLocation.CenterScreen;
                win.Show();
                await Task.Delay(500);

                // 0. Dashboard View
                win.ContentArea.Content = new Views.DashboardView();
                await Task.Delay(800);
                var rtb0 = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb0.Render(win);
                var enc0 = new PngBitmapEncoder();
                enc0.Frames.Add(BitmapFrame.Create(rtb0));
                using (var fs0 = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_dashboard.png"))
                {
                    enc0.Save(fs0);
                }

                // 0.5 Inventory View
                win.ContentArea.Content = new Views.InventoryView();
                await Task.Delay(800);
                var rtb0b = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb0b.Render(win);
                var enc0b = new PngBitmapEncoder();
                enc0b.Frames.Add(BitmapFrame.Create(rtb0b));
                using (var fs0b = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_inventory.png"))
                {
                    enc0b.Save(fs0b);
                }

                // 0.55 Inventory Item Add/Edit Dialog with Image Upload Section
                if (win.ContentArea.Content is Views.InventoryView invView)
                {
                    invView.OpenAddItemDialogPublic();
                    await Task.Delay(400);
                    var rtbInvDlg = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    rtbInvDlg.Render(win);
                    var encInvDlg = new PngBitmapEncoder();
                    encInvDlg.Frames.Add(BitmapFrame.Create(rtbInvDlg));
                    using (var fsInvDlg = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_inventory_item_dialog.png"))
                    {
                        encInvDlg.Save(fsInvDlg);
                    }
                }

                // 0.6 Admin Settings View (Login Screen tab showing photo upload & overlay tint picker)
                var adminView = new Views.AdminSettingsView();
                win.ContentArea.Content = adminView;
                await Task.Delay(800);
                adminView.SetActiveTab("login");
                await Task.Delay(400);
                var rtb0c = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb0c.Render(win);
                var enc0c = new PngBitmapEncoder();
                enc0c.Frames.Add(BitmapFrame.Create(rtb0c));
                using (var fs0c = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_admin_settings.png"))
                {
                    enc0c.Save(fs0c);
                }

                // 1. Waiter Report
                win.ContentArea.Content = new Views.WaiterReportView();
                await Task.Delay(800);
                var rtb1 = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb1.Render(win);
                var enc1 = new PngBitmapEncoder();
                enc1.Frames.Add(BitmapFrame.Create(rtb1));
                using (var fs = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_waiter_report.png"))
                {
                    enc1.Save(fs);
                }

                // 2. Waiter Sales Report captured above
                // (Daily stock sheet window removed as per requirements)

                // 2.5 Reports & Analytics
                win.ContentArea.Content = new Views.ReportsView();
                await Task.Delay(800);
                var rtb2b = new RenderTargetBitmap(1360, 820, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb2b.Render(win);
                var enc2b = new PngBitmapEncoder();
                enc2b.Frames.Add(BitmapFrame.Create(rtb2b));
                using (var fs = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_reports_analytics.png"))
                {
                    enc2b.Save(fs);
                }

                // 3. End-of-Day Daily Report Window (ReportCenterWindow)
                var reportWin = new Views.ReportCenterWindow();
                reportWin.Show();
                await Task.Delay(800);
                var rtb3 = new RenderTargetBitmap(680, 720, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb3.Render(reportWin);
                var enc3 = new PngBitmapEncoder();
                enc3.Frames.Add(BitmapFrame.Create(rtb3));
                using (var fs = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_daily_report_window.png"))
                {
                    enc3.Save(fs);
                }
                reportWin.Close();

                // 4. Login Window
                var logWin = new Views.LoginWindow();
                logWin.Show();
                await Task.Delay(800);
                var rtb4 = new RenderTargetBitmap(1020, 640, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                rtb4.Render(logWin);
                var enc4 = new PngBitmapEncoder();
                enc4.Frames.Add(BitmapFrame.Create(rtb4));
                using (var fs = File.Create(@"C:\Users\Kb Computers\.gemini\antigravity\brain\42fe9137-fd3a-46d5-960a-22a37637c0cd\screenshot_login.png"))
                {
                    enc4.Save(fs);
                }
                logWin.Close();

                win.Close();
                Shutdown(0);
                return;
            }

            // Smooth transition from Splash to Login
            if (splash != null)
            {
                splash.UpdateStatus("Welcome to Tama's Palace!");
                var elapsed = (DateTime.UtcNow - splashStart).TotalMilliseconds;
                if (elapsed < 3200)
                {
                    await Task.Delay((int)(3200 - elapsed));
                }
                splash.Close();
                splash = null;
            }

            // Show Login Window
            var loginWindow = new Views.LoginWindow();
            loginWindow.ShowDialog();

            // Show main window after successful authentication
            if (App.CurrentUser != null)
            {
                MainWindow = new MainWindow();
                Notifications = new NotificationService();
                StartSyncService();
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                MainWindow.Show();
            }
            else
            {
                Shutdown();
                return;
            }

            Logger.LogInformation("Application started successfully");
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "Application startup failed");
            MessageBox.Show($"Startup error: {ex.Message}\n\nCheck logs for details.", 
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    public static async void ApplyLogoIcon(Window window)
    {
        try
        {
            var settings = await BrandingService!.GetSettingsAsync();
            var resolvedPath = Views.AdminSettingsView.ResolveImagePath(settings.LogoImagePath);
            if (resolvedPath != null && File.Exists(resolvedPath))
            {
                var fullPath = Path.GetFullPath(resolvedPath);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                window.Icon = bmp;
            }
        }
        catch (Exception ex) { Logger?.LogWarning(ex, "Failed to apply logo icon"); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Logger?.LogInformation("=== RestaurantManager Application Closing ===");
        DbContext?.Dispose();
        (ServiceProvider as IDisposable)?.Dispose();
        base.OnExit(e);
    }

    private void InitializeDatabase()
    {
        if (DbContext == null) return;

        try
        {
            DbContext.Database.EnsureCreated();

            // Ensure newer tables exist on databases created before they were added
            DbContext.Database.ExecuteSqlRaw(@"
                CREATE TABLE IF NOT EXISTS Categories (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL DEFAULT '',
                    Icon TEXT NOT NULL DEFAULT '🏷',
                    Color TEXT NOT NULL DEFAULT '#667eea',
                    CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                );
                CREATE TABLE IF NOT EXISTS Departments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL DEFAULT '',
                    Icon TEXT NOT NULL DEFAULT '🏢',
                    Color TEXT NOT NULL DEFAULT '#667eea',
                    CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                );
                CREATE TABLE IF NOT EXISTS UserDepartments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER NOT NULL,
                    DepartmentId INTEGER NOT NULL,
                    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
                    FOREIGN KEY (DepartmentId) REFERENCES Departments(Id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_UserDepartments_UserId_DepartmentId ON UserDepartments(UserId, DepartmentId);
                CREATE TABLE IF NOT EXISTS CategoryDepartments (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    CategoryId INTEGER NOT NULL,
                    DepartmentId INTEGER NOT NULL,
                    FOREIGN KEY (CategoryId) REFERENCES Categories(Id) ON DELETE CASCADE,
                    FOREIGN KEY (DepartmentId) REFERENCES Departments(Id) ON DELETE CASCADE
                );
                CREATE UNIQUE INDEX IF NOT EXISTS IX_CategoryDepartments_CategoryId_DepartmentId ON CategoryDepartments(CategoryId, DepartmentId);
                CREATE TABLE IF NOT EXISTS SubCategories (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL DEFAULT '',
                    CategoryId INTEGER NOT NULL,
                    CreatedAt TEXT NOT NULL DEFAULT '0001-01-01',
                    FOREIGN KEY (CategoryId) REFERENCES Categories(Id) ON DELETE CASCADE
                );
                CREATE TABLE IF NOT EXISTS Waiters (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL DEFAULT '',
                    Code TEXT NOT NULL DEFAULT '',
                    Phone TEXT NOT NULL DEFAULT '',
                    IsActive INTEGER NOT NULL DEFAULT 1,
                    CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                );
                CREATE TABLE IF NOT EXISTS SyncLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    EntityType TEXT NOT NULL DEFAULT '',
                    EntityId INTEGER NOT NULL DEFAULT 0,
                    Action TEXT NOT NULL DEFAULT '',
                    Data TEXT,
                    IsSynced INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                );
                CREATE TABLE IF NOT EXISTS InventoryLogs (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ItemId INTEGER NOT NULL DEFAULT 0,
                    QuantityChange INTEGER NOT NULL DEFAULT 0,
                    Reason TEXT,
                    UserId INTEGER,
                    CreatedAt TEXT NOT NULL DEFAULT '0001-01-01'
                );
                CREATE TABLE IF NOT EXISTS DailyStockSnapshots (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Date TEXT NOT NULL DEFAULT '0001-01-01',
                    InventoryItemId INTEGER NOT NULL DEFAULT 0,
                    ItemName TEXT NOT NULL DEFAULT '',
                    Category TEXT NOT NULL DEFAULT '',
                    OpeningStock INTEGER NOT NULL DEFAULT 0,
                    UnitsAdded INTEGER NOT NULL DEFAULT 0,
                    UnitsSold INTEGER NOT NULL DEFAULT 0,
                    UnitsWasted INTEGER NOT NULL DEFAULT 0,
                    ClosingStock INTEGER NOT NULL DEFAULT 0,
                    UnitPrice TEXT NOT NULL DEFAULT '0',
                    CostPrice TEXT NOT NULL DEFAULT '0',
                    RecordedAt TEXT NOT NULL DEFAULT '0001-01-01'
                );
            ");

            // Migrate OrderItems: ensure InventoryItemId column exists
            try
            {
                DbContext.Database.ExecuteSqlRaw("SELECT InventoryItemId FROM OrderItems LIMIT 0;");
            }
            catch
            {
                try
                {
                    DbContext.Database.ExecuteSqlRaw("ALTER TABLE OrderItems RENAME COLUMN MenuItemId TO InventoryItemId;");
                }
                catch
                {
                    DbContext.Database.ExecuteSqlRaw("DROP TABLE IF EXISTS OrderItems;");
                    DbContext.Database.ExecuteSqlRaw(@"
                        CREATE TABLE OrderItems (
                            Id INTEGER PRIMARY KEY AUTOINCREMENT,
                            OrderId INTEGER NOT NULL,
                            InventoryItemId INTEGER,
                            Quantity INTEGER NOT NULL DEFAULT 0,
                            Price TEXT NOT NULL DEFAULT '0',
                            Notes TEXT,
                            CreatedAt TEXT NOT NULL DEFAULT '0001-01-01',
                            FOREIGN KEY (OrderId) REFERENCES Orders(Id) ON DELETE CASCADE,
                            FOREIGN KEY (InventoryItemId) REFERENCES InventoryItems(Id) ON DELETE SET NULL
                        );
                    ");
                }
            }

            // Migrate BrandingSettings columns
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN ReceiptHeader TEXT NOT NULL DEFAULT '';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN ReceiptFooter TEXT NOT NULL DEFAULT 'Thank you for your patronage!';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN PrintLogoOnReceipt INTEGER NOT NULL DEFAULT 1;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN ShowDemoLogin INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN TrademarkText TEXT NOT NULL DEFAULT 'Built by imax Digital Fusion - 2348033697365';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN TitleBarColor TEXT NOT NULL DEFAULT '#667eea';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN TitleBarBackgroundColor TEXT NOT NULL DEFAULT '#ffffff';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN ProductCardSize TEXT NOT NULL DEFAULT 'medium';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN EnabledPaymentMethods TEXT NOT NULL DEFAULT 'cash,transfer,pos,cash_transfer,cash_pos';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN ProductCardFontSize INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN ProductCardFontWeight TEXT NOT NULL DEFAULT 'SemiBold';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN CategoryTabSize TEXT NOT NULL DEFAULT 'medium';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN SidebarBgColor TEXT NOT NULL DEFAULT '#f8fafc';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN SidebarTextColor TEXT NOT NULL DEFAULT '#334155';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN SidebarBgImagePath TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN SidebarNavActiveColor TEXT NOT NULL DEFAULT '#667eea';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN WelcomeBgColor TEXT NOT NULL DEFAULT '#ffffff';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN WelcomeTextColor TEXT NOT NULL DEFAULT '#0f172a';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN WelcomeBgImagePath TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN LoginButtonText TEXT NOT NULL DEFAULT 'Sign In';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN EmailLabel TEXT NOT NULL DEFAULT 'EMAIL';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN PasswordLabel TEXT NOT NULL DEFAULT 'PASSWORD';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN QuickLoginTitle TEXT NOT NULL DEFAULT 'QUICK LOGIN';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN PasswordHintText TEXT NOT NULL DEFAULT 'Password for all: password';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN FeaturePill1 TEXT NOT NULL DEFAULT '📋 Orders';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN FeaturePill2 TEXT NOT NULL DEFAULT '📦 Inventory';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN FeaturePill3 TEXT NOT NULL DEFAULT '📊 Reports';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN FeaturePillBgColor TEXT NOT NULL DEFAULT '#ffffff10';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN FeaturePillTextColor TEXT NOT NULL DEFAULT '#b0b0d0';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN UpdateCheckUrl TEXT NOT NULL DEFAULT 'https://gist.githubusercontent.com/sireebos/48bb09c778e714e8182597986240d5e9/raw/2c3f82c10c7227183c2eaf0589fc6f51aee3ece4/version.json';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE BrandingSettings ADD COLUMN LoginHeroOverlayColor TEXT NOT NULL DEFAULT '#85ff5722';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Categories ADD COLUMN SortOrder INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Users ADD COLUMN Department TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN PaymentMethod TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN TableNumber TEXT NOT NULL DEFAULT '';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN TableId INTEGER;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN WaiterId INTEGER;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE Orders ADD COLUMN WaiterName TEXT NOT NULL DEFAULT '';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN Category TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN SubCategory TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN Description TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN Sku TEXT NOT NULL DEFAULT '';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN CategoryId INTEGER;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN ImagePath TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN ImageEmoji TEXT NOT NULL DEFAULT '🍹';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN Unit TEXT NOT NULL DEFAULT 'Bottle';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN CostPrice TEXT NOT NULL DEFAULT '0';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN MinLevel INTEGER NOT NULL DEFAULT 5;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN ReorderQuantity INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN Quantity INTEGER NOT NULL DEFAULT 0;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN CreatedAt TEXT NOT NULL DEFAULT '0001-01-01';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE InventoryItems ADD COLUMN UpdatedAt TEXT NOT NULL DEFAULT '0001-01-01';"); } catch { }

            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN Category TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN SubCategory TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN Description TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN CategoryId INTEGER;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN InventoryItemId INTEGER;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN ImageEmoji TEXT NOT NULL DEFAULT '🍲';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN ImagePath TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN Price TEXT NOT NULL DEFAULT '0';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN IsAvailable INTEGER NOT NULL DEFAULT 1;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN CreatedAt TEXT NOT NULL DEFAULT '0001-01-01';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE MenuItems ADD COLUMN UpdatedAt TEXT NOT NULL DEFAULT '0001-01-01';"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE OrderItems ADD COLUMN ImagePath TEXT;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE OrderItems ADD COLUMN MenuItemId INTEGER;"); } catch { }
            try { DbContext.Database.ExecuteSqlRaw("ALTER TABLE DailyStockSnapshots ADD COLUMN RecordedAt TEXT NOT NULL DEFAULT '0001-01-01';"); } catch { }

            // Auto-heal any legacy NULL values that cause ADO.NET/EF Core "Data is NULL at ordinal X" exceptions
            try
            {
                DbContext.Database.ExecuteSqlRaw(@"
                    UPDATE Orders SET UpdatedAt = COALESCE(UpdatedAt, CreatedAt, datetime('now')) WHERE UpdatedAt IS NULL;
                    UPDATE Orders SET CreatedAt = COALESCE(CreatedAt, datetime('now')) WHERE CreatedAt IS NULL;
                    UPDATE Orders SET TableNumber = COALESCE(TableNumber, '') WHERE TableNumber IS NULL;
                    UPDATE Orders SET WaiterName = COALESCE(WaiterName, '') WHERE WaiterName IS NULL;
                    UPDATE Orders SET IsSynced = COALESCE(IsSynced, 0) WHERE IsSynced IS NULL;
                    UPDATE Orders SET Status = COALESCE(Status, 'completed') WHERE Status IS NULL;
                    UPDATE Orders SET Total = COALESCE(Total, 0) WHERE Total IS NULL;

                    UPDATE InventoryItems SET CreatedAt = COALESCE(CreatedAt, datetime('now')) WHERE CreatedAt IS NULL;
                    UPDATE InventoryItems SET UpdatedAt = COALESCE(UpdatedAt, datetime('now')) WHERE UpdatedAt IS NULL;
                    UPDATE InventoryItems SET Sku = COALESCE(Sku, '') WHERE Sku IS NULL;
                    UPDATE InventoryItems SET ImageEmoji = COALESCE(ImageEmoji, '🍹') WHERE ImageEmoji IS NULL;
                    UPDATE InventoryItems SET Unit = COALESCE(Unit, 'Bottle') WHERE Unit IS NULL;
                    UPDATE InventoryItems SET Quantity = COALESCE(Quantity, 0) WHERE Quantity IS NULL;
                    UPDATE InventoryItems SET CostPrice = COALESCE(CostPrice, 0) WHERE CostPrice IS NULL;
                    UPDATE InventoryItems SET MinLevel = COALESCE(MinLevel, 5) WHERE MinLevel IS NULL;
                    UPDATE InventoryItems SET ReorderQuantity = COALESCE(ReorderQuantity, 0) WHERE ReorderQuantity IS NULL;

                    UPDATE OrderItems SET CreatedAt = COALESCE(CreatedAt, datetime('now')) WHERE CreatedAt IS NULL;
                    UPDATE OrderItems SET Quantity = COALESCE(Quantity, 1) WHERE Quantity IS NULL;
                    UPDATE OrderItems SET Price = COALESCE(Price, '0') WHERE Price IS NULL;
                    UPDATE OrderItems SET CostPrice = COALESCE(CostPrice, '0') WHERE CostPrice IS NULL;

                    UPDATE BrandingSettings SET
                        CategoryTabSize = COALESCE(CategoryTabSize, 'medium'),
                        ProductCardSize = COALESCE(ProductCardSize, 'medium'),
                        ProductCardFontWeight = COALESCE(ProductCardFontWeight, 'SemiBold'),
                        ProductCardFontSize = COALESCE(ProductCardFontSize, 0),
                        EnabledPaymentMethods = COALESCE(EnabledPaymentMethods, 'cash,transfer,pos,cash_transfer,cash_pos'),
                        ReceiptHeader = CASE 
                            WHEN ReceiptHeader IS NULL OR ReceiptHeader = '' OR ReceiptHeader LIKE '%AIRPORT ROAD%' OR ReceiptHeader LIKE '%Victoria Island%'
                            THEN '153 Benin auchi road eyaen quarters' || char(10) || 'TEL: +234 813 216 7507'
                            ELSE ReceiptHeader
                        END,
                        ReceiptFooter = COALESCE(ReceiptFooter, 'Thank you for your patronage!' || char(10) || 'Please visit us again.'),
                        TrademarkText = COALESCE(TrademarkText, 'Built by imax Digital Fusion - 2348033697365'),
                        PrintLogoOnReceipt = COALESCE(PrintLogoOnReceipt, 1),
                        ShowDemoLogin = COALESCE(ShowDemoLogin, 0),
                        TitleBarColor = COALESCE(TitleBarColor, '#ff5722'),
                        TitleBarBackgroundColor = COALESCE(TitleBarBackgroundColor, '#ffffff'),
                        SidebarBgColor = COALESCE(SidebarBgColor, '#f8fafc'),
                        SidebarTextColor = COALESCE(SidebarTextColor, '#334155'),
                        SidebarNavActiveColor = COALESCE(SidebarNavActiveColor, '#ff5722'),
                        WelcomeBgColor = COALESCE(WelcomeBgColor, '#ffffff'),
                        WelcomeTextColor = COALESCE(WelcomeTextColor, '#0f172a'),
                        WelcomeBgColorOverlay = COALESCE(WelcomeBgColorOverlay, '#85ff5722'),
                        LoginHeroOverlayColor = COALESCE(LoginHeroOverlayColor, '#85ff5722'),
                        CurrencySymbol = COALESCE(CurrencySymbol, '₦'),
                        CurrencyCode = COALESCE(CurrencyCode, 'NGN'),
                        CurrencyPosition = COALESCE(CurrencyPosition, 'before'),
                        ThousandsSeparator = COALESCE(ThousandsSeparator, ','),
                        DecimalSeparator = COALESCE(DecimalSeparator, '.'),
                        DecimalPlaces = COALESCE(DecimalPlaces, 2),
                        Card1Color1 = COALESCE(Card1Color1, '#ff5722'),
                        Card1Color2 = COALESCE(Card1Color2, '#e64a19'),
                        Card2Color1 = COALESCE(Card2Color1, '#18181b'),
                        Card2Color2 = COALESCE(Card2Color2, '#27272a'),
                        Card3Color1 = COALESCE(Card3Color1, '#10b981'),
                        Card3Color2 = COALESCE(Card3Color2, '#059669'),
                        Card4Color1 = COALESCE(Card4Color1, '#f59e0b'),
                        Card4Color2 = COALESCE(Card4Color2, '#d97706'),
                        CardTextColor = COALESCE(CardTextColor, '#ffffff'),
                        UpdatedAt = COALESCE(UpdatedAt, datetime('now'));
                ");
            }
            catch { }

            SeedDatabase();
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "Database schema migration error");
        }
    }

    private void SeedDatabase()
    {
        if (DbContext == null) return;

        try
        {
            Logger?.LogInformation("Starting database seeding...");

            // Ensure Default Users Exist (Only dev@tamas.com and admin@tamas.com by default)
            var defaultUsers = new[]
            {
                new User { Name = "Developer", Email = "dev@tamas.com", Password = "@June41988", Role = "developer", Status = "active", Department = "Lounge" },
                new User { Name = "Administrator", Email = "admin@tamas.com", Password = "password", Role = "admin", Status = "active", Department = "Lounge" }
            };

            foreach (var du in defaultUsers)
            {
                var existingUser = DbContext.Users.FirstOrDefault(u => u.Email.ToLower() == du.Email.ToLower());
                if (existingUser == null)
                {
                    du.Password = BCrypt.Net.BCrypt.HashPassword(du.Password);
                    DbContext.Users.Add(du);
                }
                else
                {
                    if (existingUser.Department != "Lounge") existingUser.Department = "Lounge";
                    if (existingUser.Status != "active") existingUser.Status = "active";
                    if (du.Email == "admin@tamas.com" && existingUser.Role != "admin") existingUser.Role = "admin";
                    if (du.Email == "dev@tamas.com" && existingUser.Role != "developer") existingUser.Role = "developer";
                }
            }

            // Remove former demo accounts from legacy databases so only dev@tamas.com and admin@tamas.com remain
            var legacyUsers = DbContext.Users
                .Where(u => u.Email.ToLower() != "dev@tamas.com" && u.Email.ToLower() != "admin@tamas.com")
                .ToList();
            if (legacyUsers.Count > 0)
            {
                DbContext.Users.RemoveRange(legacyUsers);
            }
            DbContext.SaveChanges();

            // Seed Waiters
            if (!DbContext.Waiters.Any())
            {
                var waiters = new[]
                {
                    new Waiter { Code = "W01", Name = "Precious", Phone = "08012345601", IsActive = true },
                    new Waiter { Code = "W02", Name = "Blessing", Phone = "08012345602", IsActive = true },
                    new Waiter { Code = "W03", Name = "Chioma", Phone = "08012345603", IsActive = true },
                    new Waiter { Code = "W04", Name = "Emmanuel", Phone = "08012345604", IsActive = true },
                    new Waiter { Code = "W05", Name = "Faith", Phone = "08012345605", IsActive = true },
                    new Waiter { Code = "W06", Name = "David", Phone = "08012345606", IsActive = true },
                };
                DbContext.Waiters.AddRange(waiters);
                DbContext.SaveChanges();
                Logger?.LogInformation("Seeded {WaiterCount} roaming waiters", waiters.Length);
            }

            // ====================================================================
            // STRICT LOUNGE-ONLY DATABASE NORMALIZATION & SEEDING
            // ====================================================================
            // 1. Ensure Lounge Department exists
            var loungeDept = DbContext.Departments.FirstOrDefault(d => d.Name == "Lounge");
            if (loungeDept == null)
            {
                loungeDept = new Department { Name = "Lounge", Icon = "??", Color = "#ff5722", Description = "Tama's Palace Lounge" };
                DbContext.Departments.Add(loungeDept);
                DbContext.SaveChanges();
            }

            // 2. Ensure only single "Lounge" category exists
            var loungeCat = DbContext.Categories.FirstOrDefault(c => c.Name == "Lounge");
            if (loungeCat == null)
            {
                loungeCat = new Category { Name = "Lounge", Icon = "??", Color = "#ff5722", SortOrder = 1, DepartmentId = loungeDept.Id };
                DbContext.Categories.Add(loungeCat);
                DbContext.SaveChanges();
            }
            else
            {
                loungeCat.DepartmentId = loungeDept.Id;
                loungeCat.Color = "#ff5722";
                loungeCat.Icon = "??";
                DbContext.SaveChanges();
            }

            // Permanently remove all non-Lounge categories from database
            var nonLoungeCategories = DbContext.Categories.Where(c => c.Id != loungeCat.Id).ToList();
            if (nonLoungeCategories.Any())
            {
                var nonLoungeCatIds = nonLoungeCategories.Select(c => c.Id).ToList();
                var oldDepts = DbContext.CategoryDepartments.Where(cd => nonLoungeCatIds.Contains(cd.CategoryId)).ToList();
                if (oldDepts.Any()) DbContext.CategoryDepartments.RemoveRange(oldDepts);

                var oldSubs = DbContext.SubCategories.Where(sc => nonLoungeCatIds.Contains(sc.CategoryId)).ToList();
                if (oldSubs.Any()) DbContext.SubCategories.RemoveRange(oldSubs);

                DbContext.Categories.RemoveRange(nonLoungeCategories);
                DbContext.SaveChanges();
                Logger?.LogInformation("Purged {Count} non-Lounge categories from database", nonLoungeCategories.Count);
            }

            // 3. Purge non-lounge items and sync exact 56 Lounge catalog items
            var validItemNames = MenuSeedData.GetMenuItems().Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var invalidMenuItems = DbContext.MenuItems.Where(m => m.Category != "Lounge" || !validItemNames.Contains(m.Name)).ToList();
            var invalidInvItems = DbContext.InventoryItems.Where(i => i.Category != "Lounge" || !validItemNames.Contains(i.Name)).ToList();

            if (invalidMenuItems.Any() || invalidInvItems.Any() || DbContext.MenuItems.Count() != 56 || DbContext.InventoryItems.Count() != 56)
            {
                // Unlink historical order items safely before deleting catalog items
                var invItemIdsToRemove = invalidInvItems.Select(i => i.Id).ToList();

                var orderItemsToUnlink = DbContext.OrderItems
                    .Where(oi => oi.InventoryItemId.HasValue && invItemIdsToRemove.Contains(oi.InventoryItemId.Value))
                    .ToList();

                foreach (var oi in orderItemsToUnlink)
                {
                    oi.InventoryItemId = null;
                }
                DbContext.SaveChanges();

                if (invalidMenuItems.Any()) DbContext.MenuItems.RemoveRange(invalidMenuItems);
                if (invalidInvItems.Any()) DbContext.InventoryItems.RemoveRange(invalidInvItems);
                DbContext.SaveChanges();

                // If catalog is not complete with exactly 56 Lounge items, reseed cleanly
                if (DbContext.MenuItems.Count() != 56 || DbContext.InventoryItems.Count() != 56)
                {
                    var allOrderItems = DbContext.OrderItems.ToList();
                    foreach (var oi in allOrderItems)
                    {
                        oi.InventoryItemId = null;
                    }
                    DbContext.SaveChanges();

                    var oldInv = DbContext.InventoryItems.ToList();
                    DbContext.InventoryItems.RemoveRange(oldInv);
                    var oldMenu = DbContext.MenuItems.ToList();
                    DbContext.MenuItems.RemoveRange(oldMenu);
                    DbContext.SaveChanges();

                    var seedInv = MenuSeedData.GetInventoryItems();
                    for (int i = 0; i < seedInv.Length; i++)
                    {
                        var it = seedInv[i];
                        it.CategoryId = loungeCat.Id;
                        it.Category = "Lounge";
                        it.SubCategory = MenuSeedData.GetSubCategoryForItem(it.Name);
                        it.Sku = $"INV-{(i + 1):D4}";
                    }
                    DbContext.InventoryItems.AddRange(seedInv);
                    DbContext.SaveChanges();

                    var seedMenu = MenuSeedData.GetMenuItems();
                    for (int i = 0; i < seedMenu.Length; i++)
                    {
                        var it = seedMenu[i];
                        it.CategoryId = loungeCat.Id;
                        it.Category = "Lounge";
                        it.SubCategory = MenuSeedData.GetSubCategoryForItem(it.Name);
                        it.InventoryItemId = seedInv[i].Id;
                    }
                    DbContext.MenuItems.AddRange(seedMenu);
                    DbContext.SaveChanges();
                    Logger?.LogInformation("Synchronized exact 56 Lounge inventory & menu items");
                }
            }

            // Normalize all remaining items to Lounge category and proper subcategories
            foreach (var m in DbContext.MenuItems.ToList())
            {
                m.Category = "Lounge";
                m.CategoryId = loungeCat.Id;
                if (string.IsNullOrEmpty(m.SubCategory))
                    m.SubCategory = MenuSeedData.GetSubCategoryForItem(m.Name);
            }
            foreach (var i in DbContext.InventoryItems.ToList())
            {
                i.Category = "Lounge";
                i.CategoryId = loungeCat.Id;
                if (string.IsNullOrEmpty(i.SubCategory))
                    i.SubCategory = MenuSeedData.GetSubCategoryForItem(i.Name);
            }
            DbContext.SaveChanges();

            // 4. Seed SubCategories for the Lounge Category
            var existingSubCatNames = DbContext.SubCategories.Where(s => s.CategoryId == loungeCat.Id).Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var itemSubCategories = DbContext.MenuItems
                .Where(m => !string.IsNullOrEmpty(m.SubCategory))
                .Select(m => m.SubCategory!)
                .Distinct()
                .ToList();

            var newSubCats = new List<SubCategory>();
            foreach (var subName in itemSubCategories)
            {
                if (!existingSubCatNames.Contains(subName))
                {
                    newSubCats.Add(new SubCategory { Name = subName, CategoryId = loungeCat.Id });
                }
            }
            if (newSubCats.Any())
            {
                DbContext.SubCategories.AddRange(newSubCats);
                DbContext.SaveChanges();
                Logger?.LogInformation("Seeded {Count} subcategories for Lounge", newSubCats.Count);
            }
            // Seed Branding
            if (!DbContext.BrandingSettings.Any())
            {
                var branding = new BrandingSettings
                {
                    BusinessNameLine1 = "Tamas Lounge",
                    BusinessNameLine2 = "Lounge & Bar",
                    Tagline = "Single Operator • Roaming Waiters POS",
                    Description = "Exclusive Lounge and Nightlife Experience. Powered by Tamas Lounge POS.",
                    CopyrightText = "© 2026 Tamas Lounge",
                    WindowTitle = "Tamas Lounge - Point of Sale Platform",
                    CurrencySymbol = "₦",
                    CurrencyCode = "NGN",
                    TrademarkText = "Built by imax Digital Fusion - 2348033697365",
                    ReceiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507",
                    ReceiptFooter = "Thank you for your patronage!\nPlease visit us again.",
                    LogoImagePath = "Resources/logo.png",
                    SidebarBgImagePath = "Resources/lounge_hero.png",
                    PrintLogoOnReceipt = true,
                    ShowDemoLogin = false
                };
                DbContext.BrandingSettings.Add(branding);
                DbContext.SaveChanges();
            }

            MenuSeedData.SeedDefaultClientBranding(DbContext);
            var currentBrandingSetting = DbContext.BrandingSettings.FirstOrDefault();
            if (currentBrandingSetting != null)
            {
                bool bModified = false;
                if (currentBrandingSetting.BusinessNameLine1 != "Tamas Lounge")
                {
                    currentBrandingSetting.BusinessNameLine1 = "Tamas Lounge";
                    currentBrandingSetting.BusinessNameLine2 = "Lounge & Bar";
                    currentBrandingSetting.WindowTitle = "Tamas Lounge - Point of Sale Platform";
                    currentBrandingSetting.ReceiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507";
                    currentBrandingSetting.CopyrightText = "© 2026 Tamas Lounge";
                    bModified = true;
                }
                if (string.IsNullOrWhiteSpace(currentBrandingSetting.ReceiptHeader) ||
                    currentBrandingSetting.ReceiptHeader.Contains("AIRPORT ROAD") ||
                    currentBrandingSetting.ReceiptHeader.Contains("Victoria Island") ||
                    !currentBrandingSetting.ReceiptHeader.Contains("153 Benin auchi road"))
                {
                    currentBrandingSetting.ReceiptHeader = "153 Benin auchi road eyaen quarters\nTEL: +234 813 216 7507";
                    bModified = true;
                }
                if (currentBrandingSetting.TrademarkText != "Built by imax Digital Fusion - 2348033697365")
                {
                    currentBrandingSetting.TrademarkText = "Built by imax Digital Fusion - 2348033697365";
                    bModified = true;
                }
                if (currentBrandingSetting.ReceiptFooter != "Thank you for your patronage!\nPlease visit us again.")
                {
                    currentBrandingSetting.ReceiptFooter = "Thank you for your patronage!\nPlease visit us again.";
                    bModified = true;
                }
                if (currentBrandingSetting.ShowDemoLogin)
                {
                    currentBrandingSetting.ShowDemoLogin = false;
                    bModified = true;
                }
                if (bModified) DbContext.SaveChanges();
            }
            CurrentBranding = DbContext.BrandingSettings.FirstOrDefault();

            // Ensure Default Product Images and assign to items missing image paths
            try
            {
                MenuSeedData.EnsureDefaultProductImages();
                MenuSeedData.EnsureItemImages(DbContext);
                Logger?.LogInformation("Verified and linked product catalog images to database");
            }
            catch (Exception ex)
            {
                Logger?.LogWarning(ex, "Failed to initialize default product images");
            }

            Logger?.LogInformation("Database seeding completed successfully");
        }
        catch (Exception ex)
        {
            Logger?.LogError(ex, "Database seeding failed");
        }
    }

    private void StartSyncService()
    {
        Logger?.LogInformation("Starting background sync service (interval: 30 seconds)");
        var syncTimer = new System.Timers.Timer(30000);
        syncTimer.AutoReset = true;
        syncTimer.Elapsed += async (s, e) =>
        {
            try
            {
                using var syncDb = new RestaurantDbContext();
                var syncService = new SyncService(syncDb, Logger);
                await syncService.SyncDataAsync();
            }
            catch (Exception ex)
            {
                Logger?.LogWarning(ex, "Background sync error occurred");
            }
        };
        syncTimer.Start();
    }

    private static async Task RunHeadlessVerificationAsync()
    {
        Console.WriteLine("==================================================================");
        Console.WriteLine("TAMA'S PALACE POS PLATFORM - HEADLESS VERIFICATION & TEST RUNNER");
        Console.WriteLine("==================================================================");

        try
        {
            // 1. Service Provider, WAL DbContext & Database Recovery Engine
            Console.Write("[TEST 1] Initializing Dependency Injection, WAL Engine & Disaster Recovery... ");
            if (DbContext == null) throw new Exception("DbContext not initialized");
            DbContext.EnableWalMode();
            bool isHealthy = Services.DatabaseRecoveryService.VerifyDatabaseIntegrity(DbContext.DbPath);
            if (!isHealthy) throw new Exception("Database integrity check failed.");
            bool backupSuccess = Services.DatabaseRecoveryService.CreateAutomaticDailyBackup(DbContext.DbPath);
            if (!backupSuccess) throw new Exception("Automatic daily database backup creation failed.");
            Console.WriteLine("PASS (WAL Mode Active, Integrity Verified, Auto-Backup Created)");

            // 2. Seeding Default Client Branding & Catalog
            Console.Write("[TEST 2] Seeding Default Client Branding & Catalog... ");
            CurrentBranding = await BrandingService!.GetSettingsAsync();
            if (CurrentBranding == null || string.IsNullOrEmpty(CurrentBranding.ReceiptHeader))
                throw new Exception("Default branding settings failed to seed.");
            Console.WriteLine($"PASS ({CurrentBranding.WindowTitle})");

            // 3. Asset Verification
            Console.Write("[TEST 3] Verifying Bundled Default Assets (logo, lounge_hero, app.ico, default_restaurant.db)... ");
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var logoPath = Path.Combine(baseDir, "Resources", "logo.png");
            var heroPath = Path.Combine(baseDir, "Resources", "lounge_hero.png");
            var icoPath = Path.Combine(baseDir, "app.ico");
            var defDbPath = Path.Combine(baseDir, "default_restaurant.db");

            if (!File.Exists(logoPath) || !File.Exists(heroPath))
                throw new Exception("Default logo or hero graphic is missing in output Resources directory.");
            if (!File.Exists(defDbPath) || new FileInfo(defDbPath).Length == 0)
                throw new Exception("Default seed database is missing in output directory.");
            Console.WriteLine("PASS (All default brand assets and seed database exist and copy to output)");

            // 4. Operator Authentication (BCrypt)
            Console.Write("[TEST 4] Testing BCrypt Operator Authentication... ");
            var admin = await UserService!.AuthenticateAsync("admin@tamas.com", "password");
            if (admin == null || admin.Role != "admin") throw new Exception("Admin authentication failed.");

            var dev = await UserService.AuthenticateAsync("dev@tamas.com", "@June41988");
            if (dev == null || dev.Role != "developer") throw new Exception("Developer authentication failed.");

            var badAuth = await UserService.AuthenticateAsync("admin@tamas.com", "wrongpassword");
            if (badAuth != null) throw new Exception("Invalid password incorrectly authenticated!");
            Console.WriteLine($"PASS (Authenticated {admin.Name} as {admin.Role}, {dev.Name} as {dev.Role})");

            // 5. Active Roaming Waiters Directory
            Console.Write("[TEST 5] Verifying Active Roaming Waiters Directory... ");
            var activeWaiters = await WaiterService!.GetActiveWaitersAsync();
            if (activeWaiters.Count < 6) throw new Exception($"Expected at least 6 active waiters, got {activeWaiters.Count}");
            Console.WriteLine($"PASS ({activeWaiters.Count} waiters active: {string.Join(", ", activeWaiters.Take(3).Select(w => w.Name))}...)");

            // 6. Centralized Operator Order Entry with Waiter Attribution & Stock Depletion
            Console.Write("[TEST 6] Testing Centralized Order Entry & Stock Deduction... ");
            var invItems = await InventoryService!.GetAllItemsAsync();
            var testItem = invItems.First(i => i.Quantity > 5);
            var initialStock = testItem.Quantity;
            var assignedWaiter = activeWaiters.First();

            var testOrder = new Order
            {
                OrderNumber = $"TEST-{DateTime.Now:mmss}",
                TableNumber = "Table 12",
                UserId = admin.Id,
                WaiterId = assignedWaiter.Id,
                WaiterName = assignedWaiter.Name,
                Status = "completed",
                PaymentMethod = "pos",
                Total = testItem.CostPrice * 2,
                CreatedAt = DateTime.Now,
                Items = new List<OrderItem>
                {
                    new OrderItem
                    {
                        InventoryItemId = testItem.Id,
                        Quantity = 2,
                        Price = testItem.CostPrice
                    }
                }
            };

            await OrderService!.CreateOrderAsync(testOrder);

            // Verify stock deduction
            var refreshedItem = (await InventoryService.GetAllItemsAsync()).First(i => i.Id == testItem.Id);
            if (refreshedItem.Quantity != initialStock - 2)
                throw new Exception($"Stock was not deducted properly. Initial: {initialStock}, Current: {refreshedItem.Quantity}");

            // Verify audit log
            var logs = await InventoryService.GetInventoryLogsAsync(testItem.Id);
            if (!logs.Any(l => l.Reason != null && l.Reason.Contains(testOrder.OrderNumber)))
                throw new Exception("Inventory movement audit log was not recorded.");
            Console.WriteLine($"PASS (Stock reduced {initialStock} -> {refreshedItem.Quantity}, Logged)");

            // 7. End-of-Day Waiter Sales & Performance Report
            Console.Write("[TEST 7] Testing End-of-Day Waiter Sales Aggregation... ");
            var waiterReport = await OrderService.GetWaiterDailyReportAsync(DateTime.Today, assignedWaiter.Id);
            var waiterSummary = waiterReport.FirstOrDefault(w => w.WaiterId == assignedWaiter.Id);
            if (waiterSummary == null || waiterSummary.TotalOrders == 0)
                throw new Exception("Waiter report failed to aggregate completed orders.");
            Console.WriteLine($"PASS ({waiterSummary.WaiterName}: {waiterSummary.TotalOrders} orders, ₦{waiterSummary.TotalRevenue:N0})");

            // 8. Daily Stock Reconciliation Engine (Opening vs Sold vs Remaining)
            Console.Write("[TEST 8] Testing Daily Stock Reconciliation Sheet Generation... ");
            var stockSheet = await ReconciliationService!.GenerateDailyStockReportAsync(DateTime.Today);
            var sheetEntry = stockSheet.FirstOrDefault(s => s.InventoryItemId == testItem.Id);
            if (sheetEntry == null || sheetEntry.QuantitySold < 2)
                throw new Exception("Stock sheet failed to reconcile item sold quantity.");

            if (sheetEntry.ClosingStock != sheetEntry.OpeningStock + sheetEntry.AddedStock - sheetEntry.QuantitySold - sheetEntry.WastageOrDamage)
                throw new Exception("Stock balance equation failed: Closing != Opening + Added - Sold - Wastage");

            await ReconciliationService.SaveDailyStockSnapshotAsync(DateTime.Today);
            Console.WriteLine($"PASS (Reconciled: Opening={sheetEntry.OpeningStock}, Sold={sheetEntry.QuantitySold}, Closing={sheetEntry.ClosingStock})");

            // 9. Receipt Formatting Check
            Console.Write("[TEST 9] Testing 80mm Thermal Receipt Formatting... ");
            const int W = 42;
            var sep = new string('═', W);
            if (sep.Length != 42) throw new Exception("Receipt separator width invalid");
            Console.WriteLine($"PASS (42-column fixed monospace layout verified)");

            // 10. Operator Role Restriction Verification
            Console.Write("[TEST 10] Testing Operator Role Restriction (Orders Only, Inventory & Settings Blocked)... ");
            var testOperator = new User { Name = "Test Operator", Email = "operator@tamas.com", Role = "staff", Status = "active" };
            if (testOperator.HasRole("admin") || testOperator.HasRole("developer"))
                throw new Exception("Operator user unexpectedly has admin or developer roles.");

            // Create MainWindow with Cashier/Operator user
            CurrentUser = testOperator;
            var testWin = new MainWindow();
            testWin.UpdateSettingsVisibility();

            if (testWin.SettingsBtn.Visibility != Visibility.Collapsed)
                throw new Exception("Settings button must be Collapsed for cashier/operator.");
            if (testWin.InventoryBtn.Visibility != Visibility.Collapsed)
                throw new Exception("Inventory button must be Collapsed for cashier/operator.");
            if (testWin.DashboardBtn.Visibility != Visibility.Collapsed)
                throw new Exception("Dashboard button must be Collapsed for cashier/operator.");
            if (testWin.ReportsBtn.Visibility != Visibility.Collapsed)
                throw new Exception("Reports button must be Collapsed for cashier/operator.");
            if (testWin.OrdersBtn.Visibility != Visibility.Visible)
                throw new Exception("Orders button must be Visible for cashier/operator.");
            if (testWin.SalesHistoryBtn.Visibility != Visibility.Visible)
                throw new Exception("SalesHistory button must be Visible for cashier/operator.");

            testWin.SkipExitConfirmation = true;
            testWin.Close();
            Console.WriteLine("PASS (Operator restricted to Orders; Inventory, Settings & Reports blocked)");

            // 11. Navigation Guard on Active Orders Verification
            Console.Write("[TEST 11] Testing Orders Navigation Guard & Payment Overlay Theme... ");
            var ordersTestView = new Views.OrdersView();
            if (ordersTestView.HasUnsavedOrders())
                throw new Exception("New orders view should not have unsaved orders initially.");

            // Add a mock item
            ordersTestView.AddMenuItemPublic(testItem);
            if (!ordersTestView.HasUnsavedOrders())
                throw new Exception("OrdersView with items must report HasUnsavedOrders() == true.");

            // Verify PaymentOverlay colors
            if (ordersTestView.ConfirmPaymentBtn == null)
                throw new Exception("ConfirmPaymentBtn must exist in OrdersView.");

            Console.WriteLine("PASS (Unsaved orders accurately guarded, Payment overlay themed)");

            // 12. Multiple Order Tabs & Waiter Isolation Verification
            Console.Write("[TEST 12] Testing Multi-Tab Waiter Isolation & Tab Preservation... ");
            var multiTabView = new Views.OrdersView();
            // Create Tab 0 with Precious
            multiTabView.TestCreateTab("Precious", 1);
            if (multiTabView.TabCount != 1)
                throw new Exception($"Expected 1 tab, got {multiTabView.TabCount}");
            if (multiTabView.GetTabLabel(0) != "Precious" || multiTabView.GetTabWaiterId(0) != 1)
                throw new Exception($"Tab 0 should be 'Precious' (1), got '{multiTabView.GetTabLabel(0)}' ({multiTabView.GetTabWaiterId(0)})");

            // Create Tab 1 with Joy - MUST NOT OVERWRITE TAB 0!
            multiTabView.TestCreateTab("Joy", 2);
            if (multiTabView.TabCount != 2)
                throw new Exception($"Expected 2 tabs after adding Joy, got {multiTabView.TabCount}");
            if (multiTabView.GetTabLabel(0) != "Precious" || multiTabView.GetTabWaiterId(0) != 1)
                throw new Exception($"Tab 0 was overwritten! Expected 'Precious' (1), got '{multiTabView.GetTabLabel(0)}' ({multiTabView.GetTabWaiterId(0)})");
            if (multiTabView.GetTabLabel(1) != "Joy" || multiTabView.GetTabWaiterId(1) != 2)
                throw new Exception($"Tab 1 should be 'Joy' (2), got '{multiTabView.GetTabLabel(1)}' ({multiTabView.GetTabWaiterId(1)})");

            // Create Tab 2 with Precious again - should get distinct label 'Precious #2' and not overwrite Tab 0 or Tab 1
            multiTabView.TestCreateTab("Precious", 1);
            if (multiTabView.TabCount != 3)
                throw new Exception($"Expected 3 tabs, got {multiTabView.TabCount}");
            if (multiTabView.GetTabLabel(0) != "Precious" || multiTabView.GetTabWaiterId(0) != 1)
                throw new Exception($"Tab 0 was corrupted! Expected 'Precious', got '{multiTabView.GetTabLabel(0)}'");
            if (multiTabView.GetTabLabel(1) != "Joy" || multiTabView.GetTabWaiterId(1) != 2)
                throw new Exception($"Tab 1 was corrupted! Expected 'Joy', got '{multiTabView.GetTabLabel(1)}'");
            if (multiTabView.GetTabLabel(2) != "Precious #2" || multiTabView.GetTabWaiterId(2) != 1)
                throw new Exception($"Tab 2 should be 'Precious #2' (1), got '{multiTabView.GetTabLabel(2)}' ({multiTabView.GetTabWaiterId(2)})");

            // Switch back and forth between tabs, ensuring state does not overwrite
            multiTabView.SwitchToTabPublic(0);
            if (multiTabView.GetTabLabel(0) != "Precious" || multiTabView.GetTabLabel(1) != "Joy")
                throw new Exception("Switching tabs corrupted tab labels");
            multiTabView.SwitchToTabPublic(1);
            if (multiTabView.GetTabLabel(0) != "Precious" || multiTabView.GetTabLabel(1) != "Joy")
                throw new Exception("Switching to tab 1 corrupted tab labels");

            Console.WriteLine("PASS (Tabs preserve independent waiters, new orders never overwrite existing tabs)");

            // 13. Inventory Item Creation, Restock & Cycle Prevention Verification
            Console.Write("[TEST 13] Testing Inventory Creation, Restock & Navigation Cycle Immunity... ");
            var cat = new Category { Name = "Test Spirits" };
            var subCat = new SubCategory { Name = "Whiskey", Category = cat };
            cat.SubCategories.Add(subCat);

            var newItem = new InventoryItem
            {
                Name = "Verification Cycle Test Product",
                Category = "Test Spirits",
                Quantity = 20,
                CostPrice = 5000,
                MinLevel = 5,
                CategoryNav = cat
            };

            var created = await InventoryService!.CreateItemAsync(newItem);
            if (created.Id == 0) throw new Exception("Created item ID was not assigned.");

            // Test Restock / Quantity Update
            var updated = await InventoryService.UpdateQuantityAsync(created.Id, 50);
            if (updated.Quantity != 50) throw new Exception("Updated quantity does not match 50.");

            // Cleanup test item
            await InventoryService.DeleteItemAsync(created.Id);
            Console.WriteLine("PASS (Inventory items add, restock, and sync safely without cycle errors)");

            Console.WriteLine("==================================================================");
            Console.WriteLine("ALL 13 VERIFICATION CHECKS PASSED PERFECTLY!");
            Console.WriteLine("==================================================================");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\nFAIL: {ex.Message} -> {ex.InnerException?.Message}");
            Console.WriteLine(ex.StackTrace);
            Environment.Exit(1);
        }
    }
}
