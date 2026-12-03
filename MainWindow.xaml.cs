
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using RestaurantManager.Views;
using RestaurantManager.Services;

namespace RestaurantManager;

public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();
        App.ApplyLogoIcon(this);
        LoadTrademark();
        PreviewKeyDown += HandleKeyboardShortcuts;

        // Auto-fit to screen for 1366x768 / high-DPI Windows 10/11 laptops
        var workArea = SystemParameters.WorkArea;
        if (workArea.Height <= 850 || workArea.Width <= 1400)
        {
            WindowState = WindowState.Maximized;
        }
        else
        {
            Height = Math.Min(820, workArea.Height - 30);
            Width = Math.Min(1440, workArea.Width - 30);
        }
        
        if (App.CurrentUser == null)
        {
            ShowLoginWindow();
        }
        else
        {
            UpdateUserInfo();
            UpdateSettingsVisibility();
            if (App.CurrentUser.HasRole("admin") || App.CurrentUser.HasRole("developer"))
                ShowDashboard();
            else
                NavigateToOrders();

            // Check for updates (non-blocking, skip in verify mode)
            if (!Environment.GetCommandLineArgs().Any(a => a.Contains("--verify") || a.Contains("-v")))
            {
                CheckForUpdatesAsync();
            }
        }
    }

    private bool _isClosed;
    private string? _updateDownloadUrl;

    private async void LoadTrademark()
    {
        try
        {
            var settings = await App.BrandingService!.GetSettingsAsync();
            if (_isClosed) return;
            TrademarkFooter.Text = settings.TrademarkText;
            SidebarTrademark.Text = settings.TrademarkText;

            // Update the title bar text from settings
            if (!string.IsNullOrWhiteSpace(settings.WindowTitle))
            {
                AppTitleBar.Title = "";
                Title = settings.WindowTitle;
            }
            if (!string.IsNullOrWhiteSpace(settings.BusinessNameLine1) && BrandTitleText != null)
            {
                BrandTitleText.Text = settings.BusinessNameLine1;
            }

            ApplyThemeColors(settings.TitleBarColor, settings.TitleBarBackgroundColor);

            // Load brand logo
            LoadBrandLogo(settings.LogoImagePath);
        }
        catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to load trademark settings"); }
    }

    private void LoadBrandLogo(string? logoImagePath)
    {
        try
        {
            if (BrandLogoImg == null) return;
            var resolved = Views.AdminSettingsView.ResolveImagePath(logoImagePath);
            if (!string.IsNullOrEmpty(resolved) && System.IO.File.Exists(resolved))
            {
                var bmp = new System.Windows.Media.Imaging.BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(resolved, UriKind.Absolute);
                bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                BrandLogoImg.Source = bmp;
            }
        }
        catch { }
    }

    public async void RefreshThemeColors()
    {
        try
        {
            var settings = await App.BrandingService!.GetSettingsAsync();
            if (_isClosed) return;

            // Refresh title bar name
            if (!string.IsNullOrWhiteSpace(settings.WindowTitle))
            {
                AppTitleBar.Title = "";
                Title = settings.WindowTitle;
            }

            // Refresh trademark
            TrademarkFooter.Text = settings.TrademarkText;
            SidebarTrademark.Text = settings.TrademarkText;

            ApplyThemeColors(settings.TitleBarColor, settings.TitleBarBackgroundColor);
            ApplySidebarTheme(settings);
            LoadBrandLogo(settings.LogoImagePath);
        }
        catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to refresh theme colors"); }
    }

    private void ApplyThemeColors(string titleBarColorHex, string backgroundColorHex)
    {
        try
        {
            // Apply title bar foreground color (text)
            var titleBarBrush = new System.Windows.Media.BrushConverter().ConvertFromString(titleBarColorHex) as System.Windows.Media.Brush;
            if (titleBarBrush != null && AppTitleBar != null)
            {
                AppTitleBar.Foreground = titleBarBrush;
            }

            // Apply background color to the TITLE BAR only — not the entire window
            var backgroundBrush = new System.Windows.Media.BrushConverter().ConvertFromString(backgroundColorHex) as System.Windows.Media.Brush;
            if (backgroundBrush != null && AppTitleBar != null)
            {
                AppTitleBar.Background = backgroundBrush;
            }
        }
        catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to apply theme colors"); }
    }

    private void ApplySidebarTheme(RestaurantManager.Models.BrandingSettings settings)
    {
        try
        {
            // Sidebar background color only (images are for login screen)
            try { SidebarPanel.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(settings.SidebarBgColor)); } catch { }
        }
        catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to apply sidebar theme"); }
    }

    private void ShowLoginWindow()
    {
        Hide();
        var loginWindow = new LoginWindow();
        loginWindow.ShowDialog();

        if (_isClosed) return;

        if (App.CurrentUser == null)
        {
            Close();
        }
        else
        {
            Show();
            UpdateUserInfo();
            UpdateSettingsVisibility();
            if (App.CurrentUser!.HasRole("admin") || App.CurrentUser.HasRole("developer"))
                ShowDashboard();
            else
                NavigateToOrders();

            // Check for updates after re-login
            CheckForUpdatesAsync();
        }
    }

    private void UpdateUserInfo()
    {
        var name = App.CurrentUser?.Name ?? "User";
        UserLabel.Text = name;
        var role = App.CurrentUser?.Role ?? "—";
        UserRoleLabel.Text = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(role);

        // Extract initials (e.g. "John Doe" → "JD")
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var initials = parts.Length >= 2
            ? $"{parts[0][0]}{parts[^1][0]}"
            : name.Length >= 1 ? name[..1] : "U";
        UserInitials.Text = initials.ToUpper();
    }

    private void SetActiveNav(string page)
    {
        if (DashboardIndicator != null) DashboardIndicator.Visibility = page == "dashboard" ? Visibility.Visible : Visibility.Collapsed;
        if (OrdersIndicator != null) OrdersIndicator.Visibility = page == "orders" ? Visibility.Visible : Visibility.Collapsed;
        if (SalesHistoryIndicator != null) SalesHistoryIndicator.Visibility = page == "saleshistory" ? Visibility.Visible : Visibility.Collapsed;
        if (WaiterReportIndicator != null) WaiterReportIndicator.Visibility = page == "waiter_report" ? Visibility.Visible : Visibility.Collapsed;
        if (DailyStockIndicator != null) DailyStockIndicator.Visibility = page == "daily_stock" ? Visibility.Visible : Visibility.Collapsed;
        if (InventoryIndicator != null) InventoryIndicator.Visibility = page == "inventory" ? Visibility.Visible : Visibility.Collapsed;
        if (ReportsIndicator != null) ReportsIndicator.Visibility = page == "reports" ? Visibility.Visible : Visibility.Collapsed;
        if (SettingsIndicator != null) SettingsIndicator.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;

        if (ActiveSectionLabel != null)
        {
            if (page == "orders")
            {
                if (ActiveSectionBorder != null) ActiveSectionBorder.Visibility = Visibility.Collapsed;
                if (QuickOrdersBtn != null)
                {
                    QuickOrdersBtn.Background = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
                    QuickOrdersBtn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xe6, 0x4a, 0x19));
                    QuickOrdersText.Foreground = Brushes.White;
                }
            }
            else
            {
                if (ActiveSectionBorder != null) ActiveSectionBorder.Visibility = Visibility.Visible;
                ActiveSectionLabel.Text = page switch
                {
                    "dashboard" => "📊 Dashboard",
                    "saleshistory" => "📜 Sales History",
                    "waiter_report" => "🧑‍🍳 Waiter Sales",
                    "daily_stock" => "📋 Daily Stock Sheet",
                    "inventory" => "📦 Inventory",
                    "reports" => "📈 Reports",
                    "settings" => "⚙ Settings",
                    _ => "Tama's Palace"
                };

                if (QuickOrdersBtn != null)
                {
                    QuickOrdersBtn.Background = new SolidColorBrush(Color.FromRgb(0xff, 0xf1, 0xed));
                    QuickOrdersBtn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xff, 0xcc, 0xbc));
                    QuickOrdersText.Foreground = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
                }
            }
        }
    }

    private async System.Threading.Tasks.Task<bool> CanNavigateAwayFromOrdersAsync(string destination)
    {
        if (ContentArea.Content is OrdersView ov && ov.HasUnsavedOrders())
        {
            return await ov.ConfirmDiscardOrdersAsync(destination);
        }
        return true;
    }

    private async void DashboardBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!await CanNavigateAwayFromOrdersAsync("Dashboard")) return;
        SidebarPanel.Visibility = Visibility.Visible;
        ShowDashboard();
    }

    public void NavigateToOrders() => OrdersBtn_Click(this, new RoutedEventArgs());

    private void OrdersBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ContentArea.Content is OrdersView existingOrdersView)
        {
            existingOrdersView.ShowNewOrders();
            SidebarPanel.Visibility = Visibility.Visible;
            SetActiveNav("orders");
            return;
        }

        var ordersView = new OrdersView();
        ordersView.BackRequested += OrdersView_BackRequested;
        ContentArea.Content = ordersView;
        SidebarPanel.Visibility = Visibility.Visible;
        SetActiveNav("orders");
    }

    private void SalesHistoryBtn_Click(object sender, RoutedEventArgs e)
    {
        if (ContentArea.Content is OrdersView existingOrdersView)
        {
            existingOrdersView.ShowOrderHistory();
            SidebarPanel.Visibility = Visibility.Visible;
            SetActiveNav("saleshistory");
            return;
        }

        var ordersView = new OrdersView();
        ordersView.BackRequested += OrdersView_BackRequested;
        ordersView.OpenToHistory = true;
        ContentArea.Content = ordersView;
        SidebarPanel.Visibility = Visibility.Visible;
        SetActiveNav("saleshistory");
    }

    private async void WaiterReportBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access Waiter Sales Reports.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        if (!await CanNavigateAwayFromOrdersAsync("Waiter Sales Report")) return;
        try
        {
            SidebarPanel.Visibility = Visibility.Visible;
            ContentArea.Content = new WaiterReportView();
            SetActiveNav("waiter_report");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open Waiter Report: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void DailyStockBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access the Daily Stock Sheet.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        if (!await CanNavigateAwayFromOrdersAsync("Daily Stock Sheet")) return;
        try
        {
            SidebarPanel.Visibility = Visibility.Visible;
            ContentArea.Content = new DailyStockView();
            SetActiveNav("daily_stock");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open Daily Stock Sheet: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OrdersView_BackRequested()
    {
        SidebarPanel.Visibility = Visibility.Visible;
        if (App.CurrentUser != null && (App.CurrentUser.HasRole("admin") || App.CurrentUser.HasRole("developer")))
            ShowDashboard();
        else
            NavigateToOrders();
    }

    private async void InventoryBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access Inventory Management.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        if (!await CanNavigateAwayFromOrdersAsync("Inventory")) return;
        SidebarPanel.Visibility = Visibility.Visible;
        ContentArea.Content = new InventoryView();
        SetActiveNav("inventory");
    }

    private async void SettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access System Settings.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        if (!await CanNavigateAwayFromOrdersAsync("Settings")) return;
        SidebarPanel.Visibility = Visibility.Visible;
        ContentArea.Content = new AdminSettingsView();
        SetActiveNav("settings");
    }

    private async void ReportsBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access Reports & Analytics.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        if (!await CanNavigateAwayFromOrdersAsync("Reports & Analytics")) return;
        try
        {
            SidebarPanel.Visibility = Visibility.Visible;
            ContentArea.Content = new ReportsView();
            SetActiveNav("reports");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open Reports: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ReportCenterBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access the End-of-Day Daily Report Window.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        try
        {
            var win = new ReportCenterWindow();
            win.Owner = this;
            win.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not open End-of-Day Daily Report: {ex.Message}\n\n{ex.StackTrace}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void CheckUpdatesMenuBtn_Click(object sender, RoutedEventArgs e)
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            MessageBox.Show("Access Denied: Operators do not have permission to access Software Updates.", "Permission Denied", MessageBoxButton.OK, MessageBoxImage.Warning);
            NavigateToOrders();
            return;
        }
        if (!await CanNavigateAwayFromOrdersAsync("Software Updates")) return;
        SidebarPanel.Visibility = Visibility.Visible;
        ContentArea.Content = new AdminSettingsView("updates");
        SetActiveNav("settings");
    }

    private void HelpBtn_Click(object sender, RoutedEventArgs e)
    {
        var help = new ShortcutsHelpWindow();
        help.Owner = this;
        help.ShowDialog();
    }

    private async void LogoutBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!await CanNavigateAwayFromOrdersAsync("Sign Out")) return;
        App.CurrentUser = null;
        ShowLoginWindow();
    }

    public void UpdateSettingsVisibility()
    {
        var user = App.CurrentUser;
        bool isAdminOrDev = user != null && (user.HasRole("developer") || user.HasRole("admin"));
        if (DashboardBtn != null) DashboardBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (InventoryBtn != null) InventoryBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (SettingsBtn != null) SettingsBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (CheckUpdatesMenuBtn != null) CheckUpdatesMenuBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (ReportsBtn != null) ReportsBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (WaiterReportBtn != null) WaiterReportBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (ReportCenterBtn != null) ReportCenterBtn.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (AdminSep1 != null) AdminSep1.Visibility = isAdminOrDev ? Visibility.Visible : Visibility.Collapsed;
        if (InventoryIndicator != null) InventoryIndicator.Visibility = Visibility.Collapsed;
    }

    private void ShowDashboard()
    {
        var user = App.CurrentUser;
        if (user == null || (!user.HasRole("admin") && !user.HasRole("developer")))
        {
            NavigateToOrders();
            return;
        }
        ContentArea.Content = new DashboardView();
        UpdateUserInfo();
        SetActiveNav("dashboard");
    }

    private void ShowStaffHome()
    {
        SidebarPanel.Visibility = Visibility.Visible;
        var welcomePanel = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        welcomePanel.Children.Add(new TextBlock
        {
            Text = $"Welcome, {App.CurrentUser?.Name ?? "User"}!",
            FontSize = 28, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x0f, 0x17, 0x2a)),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10)
        });
        welcomePanel.Children.Add(new TextBlock
        {
            Text = "Select an option from the sidebar to get started.",
            FontSize = 14,
            Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xa3, 0xb8)),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        ContentArea.Content = welcomePanel;
        SetActiveNav("");
    }

    // ─── KEYBOARD SHORTCUTS ───

    private void HandleKeyboardShortcuts(object sender, KeyEventArgs e)
    {
        // Don't intercept if typing in a text field
        if (e.OriginalSource is System.Windows.Controls.TextBox || e.OriginalSource is System.Windows.Controls.PasswordBox)
        {
            // Only allow Escape from text fields
            if (e.Key != Key.Escape) return;
        }

        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var activeView = ContentArea.Content;

        // ─── F12: SHOW HELP ───
        if (e.Key == Key.F12)
        {
            var help = new ShortcutsHelpWindow();
            help.Owner = this;
            help.ShowDialog();
            e.Handled = true;
            return;
        }

        // ─── GLOBAL NAVIGATION (F-keys) ───
        switch (e.Key)
        {
            case Key.F1:
                DashboardBtn_Click(this, new RoutedEventArgs());
                e.Handled = true; return;
            case Key.F2:
                OrdersBtn_Click(this, new RoutedEventArgs());
                e.Handled = true; return;
            case Key.F3:
                SalesHistoryBtn_Click(this, new RoutedEventArgs());
                e.Handled = true; return;
            case Key.F4:
                if (InventoryBtn.Visibility == Visibility.Visible)
                    InventoryBtn_Click(this, new RoutedEventArgs());
                e.Handled = true; return;
            case Key.F5:
                if (ReportsBtn.Visibility == Visibility.Visible)
                    ReportsBtn_Click(this, new RoutedEventArgs());
                e.Handled = true; return;
        }

        // ─── ORDERS VIEW SHORTCUTS ───
        if (activeView is OrdersView ordersView)
        {
            switch (e.Key)
            {
                case Key.P when ctrl:
                    ordersView.ShortcutPlaceOrder();
                    e.Handled = true; return;
                case Key.N when ctrl:
                    ordersView.ShortcutNewTab();
                    e.Handled = true; return;
                case Key.S when ctrl:
                    ordersView.ShortcutSaveDraft();
                    e.Handled = true; return;
                case Key.H when ctrl:
                    ordersView.ShortcutHistory();
                    e.Handled = true; return;
                case Key.T when ctrl:
                    ordersView.ShortcutNewTab();
                    e.Handled = true; return;
                case Key.W when ctrl:
                    ordersView.ShortcutCloseTab();
                    e.Handled = true; return;
                case Key.Delete when ctrl:
                    ordersView.ShortcutClearOrder();
                    e.Handled = true; return;
                case Key.Escape:
                    ordersView.ShortcutEscape();
                    e.Handled = true; return;
                case Key.F when ctrl:
                    ordersView.ShortcutFocusSearch();
                    e.Handled = true; return;
            }
        }

        // ─── DASHBOARD & REPORTS VIEW SHORTCUTS ───
        if (activeView is DashboardView dashboardView)
        {
            if (e.Key == Key.P && ctrl)
            {
                dashboardView.ShortcutPrintEndOfDay();
                e.Handled = true; return;
            }
        }
        if (activeView is ReportsView reportsView)
        {
            if (e.Key == Key.P && ctrl)
            {
                reportsView.ShortcutPrintEndOfDay();
                e.Handled = true; return;
            }
        }
    }

    public bool SkipExitConfirmation { get; set; } = false;

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        bool isAutomated = Environment.GetCommandLineArgs().Any(a => a.Contains("--verify") || a.Contains("-v") || a.Contains("--capture"));
        if (!SkipExitConfirmation && !isAutomated && App.CurrentUser != null)
        {
            if (ContentArea.Content is OrdersView ov && ov.HasUnsavedOrders())
            {
                var discardResult = MessageBox.Show(
                    "You have active order items in progress that have not been placed.\n\nExiting will discard all unsaved order data.\n\nAre you sure you want to exit?",
                    "⚠️ Unsaved Order Warning",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (discardResult != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
            else
            {
                var result = MessageBox.Show("Are you sure you want to exit?", "Confirm Exit",
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (result != MessageBoxResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
            }
        }
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _isClosed = true;
        if (App.CurrentUser != null)
        {
            App.CurrentUser = null;
        }
        base.OnClosed(e);
    }

    // ─── UPDATE CHECK ───

    private UpdateInfo? _pendingUpdateInfo;
    private bool _isDownloadingUpdate;

    public void ShowUpdateBanner(UpdateInfo updateInfo)
    {
        if (updateInfo == null) return;

        _pendingUpdateInfo = updateInfo;
        _updateDownloadUrl = updateInfo.DownloadUrl;
        var currentVer = App.UpdateService!.GetCurrentVersion();
        UpdateMessage.Text = $"Update available: v{updateInfo.LatestVersion} (current: v{currentVer.Major}.{currentVer.Minor}.{currentVer.Build})";
        UpdateNotes.Text = string.IsNullOrWhiteSpace(updateInfo.ReleaseNotes) ? "" : updateInfo.ReleaseNotes;
        UpdateDownloadBtn.Visibility = string.IsNullOrWhiteSpace(updateInfo.DownloadUrl)
            ? System.Windows.Visibility.Collapsed
            : System.Windows.Visibility.Visible;
        UpdateBanner.Visibility = System.Windows.Visibility.Visible;
    }

    private async void CheckForUpdatesAsync()
    {
        try
        {
            if (App.UpdateService == null || App.BrandingService == null) return;

            var settings = await App.BrandingService.GetSettingsAsync();
            var updateInfo = await App.UpdateService.CheckForUpdateAsync(settings.UpdateCheckUrl);

            if (_isClosed) return;

            if (updateInfo != null)
            {
                ShowUpdateBanner(updateInfo);
            }
        }
        catch (Exception ex)
        {
            App.Logger?.LogWarning(ex, "Update check failed silently");
        }
    }

    private void UpdateBanner_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _ = StartInAppUpdateFromBannerAsync();
    }

    private void UpdateDownload_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _ = StartInAppUpdateFromBannerAsync();
    }

    private async Task StartInAppUpdateFromBannerAsync()
    {
        if (_isDownloadingUpdate || string.IsNullOrWhiteSpace(_updateDownloadUrl)) return;

        if (!UpdateService.IsDirectInstallerUrl(_updateDownloadUrl) || App.UpdateService == null)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = _updateDownloadUrl,
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to open download URL"); }
            return;
        }

        var targetVersion = _pendingUpdateInfo?.LatestVersion ?? "latest";
        var confirm = MessageBox.Show(
            $"Download and install Tamas Lounge POS v{targetVersion} now?\n\nA backup of your database will be created automatically and all data/settings will be preserved.",
            "Install Software Update",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (confirm != MessageBoxResult.Yes) return;

        _isDownloadingUpdate = true;
        var originalContent = UpdateDownloadBtn.Content;
        UpdateDownloadBtn.IsEnabled = false;
        UpdateDownloadBtn.Content = "Downloading 0%...";

        try
        {
            var progress = new Progress<int>(pct =>
            {
                UpdateDownloadBtn.Content = $"Downloading {pct}%...";
            });
            var installerPath = await App.UpdateService.DownloadInstallerAsync(_updateDownloadUrl, targetVersion, progress);
            if (!string.IsNullOrWhiteSpace(installerPath))
            {
                UpdateDownloadBtn.Content = "Launching installer...";
                if (!App.UpdateService.LaunchInstallerAndExit(installerPath))
                {
                    MessageBox.Show("Downloaded the update installer, but could not launch it automatically.", "Update Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        catch (Exception ex)
        {
            App.Logger?.LogWarning(ex, "In-app update download failed");
            MessageBox.Show($"Could not download the update installer:\n{ex.Message}", "Update Download Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _isDownloadingUpdate = false;
            if (!_isClosed)
            {
                UpdateDownloadBtn.IsEnabled = true;
                UpdateDownloadBtn.Content = originalContent;
            }
        }
    }

    private void UpdateDismiss_Click(object sender, RoutedEventArgs e)
    {
        UpdateBanner.Visibility = System.Windows.Visibility.Collapsed;
    }

    // ─── TOP HEADER WINDOW DRAGGING & REPOSITIONING ───

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;

    private void TopHeaderGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // If clicking an interactive control (button, menu, input), allow normal click processing
        if (IsInteractiveControl(e.OriginalSource as DependencyObject))
        {
            return;
        }

        // Double-click on non-interactive header toggles Maximize / Restore
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            e.Handled = true;
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            // If window is currently maximized, smoothly unmaximize proportionally around the cursor
            if (WindowState == WindowState.Maximized)
            {
                var mouseScreenPos = PointToScreen(e.GetPosition(this));
                var percentX = e.GetPosition(this).X / Math.Max(1, ActualWidth);

                WindowState = WindowState.Normal;

                Left = mouseScreenPos.X - (ActualWidth * percentX);
                Top = mouseScreenPos.Y - 18;
            }

            try
            {
                var helper = new WindowInteropHelper(this);
                if (helper.Handle != IntPtr.Zero)
                {
                    ReleaseCapture();
                    SendMessage(helper.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                    return;
                }
            }
            catch { }

            try
            {
                DragMove();
            }
            catch { }
        }
    }

    private static bool IsInteractiveControl(DependencyObject? element)
    {
        while (element != null && element is not MainWindow)
        {
            if (element is ButtonBase ||
                element is MenuItem ||
                element is Menu ||
                element is TextBoxBase ||
                element is PasswordBox ||
                element is ComboBox)
            {
                return true;
            }
            element = VisualTreeHelper.GetParent(element);
        }
        return false;
    }
}
