
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Input;
using System.Printing;
using RestaurantManager.Models;

namespace RestaurantManager.Views;

public partial class OrdersView : UserControl
{
    private List<InventoryItem> _allMenuItems = new();
    private List<SubCategory> _allSubCategories = new();
    private string _selectedCategory = "All";
    private string _selectedSubCategory = "All";
    private HashSet<string>? _allowedCategories = null;
    private BrandingSettings _settings = new();

    // ─── MULTI-TAB STATE ───
    private List<OrderTabData> _orderTabs = new();
    private int _activeTabIndex = -1;
    private bool _isSwitchingTabs = false;

    public event Action? BackRequested;
    public bool OpenToHistory { get; set; } = false;

    public OrdersView()
    {
        InitializeComponent();
        Loaded += async (s, e) =>
        {
            await LoadSettings();
            await LoadWaiters();
            LoadMenuItems();
            if (OpenToHistory)
            {
                // We still need an underlying blank tab in case they edit an order later
                CreateNewOrderTab();

                // Go directly to order history
                NewOrderPanel.Visibility = Visibility.Collapsed;
                OrderHistoryPanel.Visibility = Visibility.Visible;
                OrderTabsStrip.Visibility = Visibility.Collapsed;
                TabNewOrder.Visibility = Visibility.Visible;
                TabOrderHistory.Visibility = Visibility.Collapsed;
                LoadOrderHistory();
            }
            else
            {
                // On opening POS Orders, prompt the operator to select the roaming waiter first
                ShowWaiterPromptForNewTab();
            }
        };
    }

    private async Task LoadWaiters()
    {
        try
        {
            var waiters = await App.WaiterService!.GetActiveWaitersAsync();
            _isSwitchingTabs = true;
            try
            {
                OrderWaiterComboBox.ItemsSource = waiters;
                // Never auto-pick a random waiter by default
                OrderWaiterComboBox.SelectedIndex = -1;
            }
            finally
            {
                _isSwitchingTabs = false;
            }
        }
        catch (Exception ex)
        {
            App.Logger?.LogWarning(ex, "Failed to load active waiters");
        }
    }

    // ─── HELPER CLASSES ───

    public class OrderItemEntry
    {
        public int InventoryItemId { get; set; }
        public string Name { get; set; } = "";
        public decimal Price { get; set; }
        public int Quantity { get; set; } = 1;
        public string? ImagePath { get; set; }
        public decimal Total => Price * Quantity;
    }

    private class OrderTabData
    {
        public string Label { get; set; } = "New Order";
        public List<OrderItemEntry> Items { get; set; } = new();
        public string TableNumber { get; set; } = "";
        public int? WaiterId { get; set; }
        public string WaiterName { get; set; } = "";
        public string Notes { get; set; } = "";
        public int? EditingOrderId { get; set; }
    }

    // ─── CURRENCY ───

    private async System.Threading.Tasks.Task LoadSettings()
    {
        try
        {
            _settings = await App.BrandingService!.GetSettingsAsync();
        }
        catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to load branding settings"); }
    }

    private string Fmt(decimal amount) => _settings.FormatCurrency(amount);

    public async void RefreshSettingsAndMenu()
    {
        await LoadSettings();
        BuildCategoryTabs();
        RenderMenuItems();
    }

    // ─── KEYBOARD SHORTCUTS (called from MainWindow) ───

    public void ShortcutPlaceOrder() => PlaceOrder_Click(this, new RoutedEventArgs());
    public void ShortcutNewTab() => ShowWaiterPromptForNewTab();
    public void AddMenuItemPublic(InventoryItem item) => AddMenuItemToOrder(item);
    public void SwitchToTabPublic(int index) => SwitchToTab(index);
    public void TestCreateTab(string waiterName, int waiterId) => ConfirmWaiterAndCreateTab(waiterName, waiterId);
    public string GetTabLabel(int index) => (index >= 0 && index < _orderTabs.Count) ? _orderTabs[index].Label : "";
    public int? GetTabWaiterId(int index) => (index >= 0 && index < _orderTabs.Count) ? _orderTabs[index].WaiterId : null;
    public string GetTabWaiterName(int index) => (index >= 0 && index < _orderTabs.Count) ? _orderTabs[index].WaiterName : "";
    public int TabCount => _orderTabs.Count;
    public void ShortcutSaveDraft() => SaveDraft_Click(this, new RoutedEventArgs());
    public void ShortcutHistory() => TabOrderHistory_Click(this, new RoutedEventArgs());
    public void ShortcutClearOrder() => ClearOrder_Click(this, new RoutedEventArgs());
    public void ShortcutFocusSearch() { MenuSearchBox.Focus(); MenuSearchBox.SelectAll(); }
    public void ShortcutEscape()
    {
        if (WaiterSelectOverlay.Visibility == Visibility.Visible)
            WaiterSelectOverlay.Visibility = Visibility.Collapsed;
        else if (PaymentOverlay.Visibility == Visibility.Visible)
            PaymentOverlay.Visibility = Visibility.Collapsed;
        else if (OrderDetailOverlay.Visibility == Visibility.Visible)
            OrderDetailOverlay.Visibility = Visibility.Collapsed;
    }

    // ─── TAB SWITCHING & EXTERNAL NAVIGATION GUARDS ───

    public bool HasUnsavedOrders()
    {
        try
        {
            SaveCurrentTabState();
            return _orderTabs != null && _orderTabs.Any(t => t.Items != null && t.Items.Count > 0);
        }
        catch
        {
            return false;
        }
    }

    public async System.Threading.Tasks.Task<bool> ConfirmDiscardOrdersAsync(string destination = "navigating away")
    {
        if (!HasUnsavedOrders()) return true;

        int totalItems = _orderTabs.Sum(t => t.Items?.Count ?? 0);
        int activeTabs = _orderTabs.Count(t => t.Items != null && t.Items.Count > 0);

        string action = string.IsNullOrWhiteSpace(destination) ? "Navigating away" : $"Navigating to {destination}";
        string message = $"You have active order items in progress ({totalItems} item(s) in {activeTabs} open tab(s)).\n\n" +
                         $"{action} will close the order window and your unsaved order data will be lost.\n\n" +
                         "Are you sure you want to leave?";

        if (App.Notifications != null)
        {
            return await App.Notifications.ShowConfirmAsync("⚠️ Unsaved Order Warning", message);
        }
        else
        {
            var res = MessageBox.Show(message, "⚠️ Discard Order Warning", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            return res == MessageBoxResult.Yes;
        }
    }

    public void ShowOrderHistory()
    {
        TabOrderHistory_Click(this, new RoutedEventArgs());
    }

    public void ShowNewOrders()
    {
        ShowNewOrderPanel();
        _isSwitchingTabs = true;
        try
        {
            RestoreTabState();
        }
        finally
        {
            _isSwitchingTabs = false;
        }
    }

    private async void BackBtn_Click(object sender, RoutedEventArgs e)
    {
        if (!await ConfirmDiscardOrdersAsync("the previous screen")) return;
        BackRequested?.Invoke();
    }

    private void TabNewOrder_Click(object sender, RoutedEventArgs e)
    {
        ShowWaiterPromptForNewTab();
    }

    private int? _promptSelectedWaiterId;

    public void ShowWaiterPromptForNewTab(bool clearSelection = true)
    {
        SaveCurrentTabState();
        WaiterChipsPanel.Children.Clear();
        _promptSelectedWaiterId = null;

        var waiters = OrderWaiterComboBox.ItemsSource as System.Collections.IEnumerable;
        if (waiters != null)
        {
            foreach (var obj in waiters)
            {
                if (obj is Waiter w)
                {
                    var btn = new Button
                    {
                        Margin = new Thickness(0, 0, 8, 8),
                        Padding = new Thickness(14, 8, 14, 8),
                        Cursor = Cursors.Hand,
                        Background = new SolidColorBrush(Color.FromRgb(0xfa, 0xf8, 0xf5)),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(0xe4, 0xe4, 0xe7)),
                        BorderThickness = new Thickness(1.5),
                        Tag = w
                    };
                    if (Resources["OrdBtn"] is Style btnStyle)
                    {
                        btn.Style = btnStyle;
                    }

                    var sp = new StackPanel { Orientation = Orientation.Horizontal };
                    sp.Children.Add(new TextBlock { Text = "🧑‍🍳", Margin = new Thickness(0, 0, 6, 0), FontSize = 13 });
                    sp.Children.Add(new TextBlock { Text = w.Name, FontSize = 13, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)) });
                    btn.Content = sp;

                    btn.Click += (s, e) =>
                    {
                        var clicked = (Waiter)((Button)s).Tag;
                        _promptSelectedWaiterId = clicked.Id;
                        WaiterPromptInput.Text = clicked.Name;
                        ConfirmWaiterAndCreateTab(clicked.Name, clicked.Id);
                    };

                    WaiterChipsPanel.Children.Add(btn);
                }
            }
        }

        if (!clearSelection && OrderWaiterComboBox.SelectedItem is Waiter currentWaiter)
        {
            WaiterPromptInput.Text = currentWaiter.Name;
            _promptSelectedWaiterId = currentWaiter.Id;
        }
        else
        {
            WaiterPromptInput.Text = "";
            _promptSelectedWaiterId = null;
        }

        WaiterSelectOverlay.Visibility = Visibility.Visible;
        ShowNewOrderPanel();
        WaiterPromptInput.Focus();
        WaiterPromptInput.SelectAll();
    }

    private void WaiterPromptCancel_Click(object sender, RoutedEventArgs e)
    {
        WaiterSelectOverlay.Visibility = Visibility.Collapsed;
        if (_orderTabs.Count == 0)
        {
            CreateNewOrderTab(null, null, autoAssignFromCombo: false);
        }
    }

    private void WaiterPromptSkip_Click(object sender, RoutedEventArgs e)
    {
        WaiterSelectOverlay.Visibility = Visibility.Collapsed;
        if (_orderTabs.Count == 0)
        {
            CreateNewOrderTab(null, null, autoAssignFromCombo: false);
        }
    }

    private void WaiterPromptConfirm_Click(object sender, RoutedEventArgs e)
    {
        var name = WaiterPromptInput.Text.Trim();
        ConfirmWaiterAndCreateTab(string.IsNullOrWhiteSpace(name) ? null : name, _promptSelectedWaiterId);
    }

    private void WaiterPromptInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            var name = WaiterPromptInput.Text.Trim();
            ConfirmWaiterAndCreateTab(string.IsNullOrWhiteSpace(name) ? null : name, _promptSelectedWaiterId);
        }
        else if (e.Key == Key.Escape)
        {
            WaiterSelectOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private void ConfirmWaiterAndCreateTab(string? waiterName, int? waiterId)
    {
        WaiterSelectOverlay.Visibility = Visibility.Collapsed;

        if (!waiterId.HasValue && !string.IsNullOrWhiteSpace(waiterName) && OrderWaiterComboBox.ItemsSource is System.Collections.IEnumerable waiters)
        {
            foreach (var obj in waiters)
            {
                if (obj is Waiter w && w.Name.Equals(waiterName, StringComparison.OrdinalIgnoreCase))
                {
                    waiterId = w.Id;
                    break;
                }
            }
        }

        // Creating a new order always creates a distinct new tab
        CreateNewOrderTab(waiterName, waiterId);
        MenuSearchBox.Focus();
    }

    private void TabOrderHistory_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrentTabState();
        NewOrderPanel.Visibility = Visibility.Collapsed;
        OrderHistoryPanel.Visibility = Visibility.Visible;
        OrderTabsStrip.Visibility = Visibility.Collapsed;
        TabNewOrder.Visibility = Visibility.Visible;
        TabOrderHistory.Visibility = Visibility.Collapsed;
        LoadOrderHistory();
    }

    private void ShowNewOrderPanel()
    {
        NewOrderPanel.Visibility = Visibility.Visible;
        OrderHistoryPanel.Visibility = Visibility.Collapsed;
        OrderTabsStrip.Visibility = Visibility.Visible;
        TabNewOrder.Visibility = Visibility.Visible;
        TabOrderHistory.Visibility = Visibility.Visible;
    }

    // ─── ORDER TABS ───

    private void CreateNewOrderTab(string? customWaiterName = null, int? customWaiterId = null, bool autoAssignFromCombo = false)
    {
        SaveCurrentTabState();
        var tab = new OrderTabData();

        string resolvedWaiterName = "";
        int? resolvedWaiterId = customWaiterId;

        if (!string.IsNullOrWhiteSpace(customWaiterName))
        {
            resolvedWaiterName = customWaiterName;
            if (!resolvedWaiterId.HasValue && OrderWaiterComboBox.ItemsSource is System.Collections.IEnumerable waiters)
            {
                foreach (var obj in waiters)
                {
                    if (obj is Waiter w && w.Name.Equals(customWaiterName, StringComparison.OrdinalIgnoreCase))
                    {
                        resolvedWaiterId = w.Id;
                        break;
                    }
                }
            }
        }
        else if (autoAssignFromCombo)
        {
            if (OrderWaiterComboBox.SelectedItem is Waiter sw)
            {
                resolvedWaiterId = sw.Id;
                resolvedWaiterName = sw.Name;
            }
        }

        tab.WaiterId = resolvedWaiterId;
        tab.WaiterName = resolvedWaiterName;

        if (!string.IsNullOrWhiteSpace(resolvedWaiterName))
        {
            tab.Label = GenerateWaiterTabName(resolvedWaiterName, resolvedWaiterId ?? 0, -1);
        }
        else
        {
            var tabNumber = _orderTabs.Count + 1;
            tab.Label = $"Order #{tabNumber}";
        }

        _orderTabs.Add(tab);
        _activeTabIndex = _orderTabs.Count - 1;
        ShowNewOrderPanel();
        RenderOrderTabs();

        _isSwitchingTabs = true;
        try
        {
            RestoreTabState();
        }
        finally
        {
            _isSwitchingTabs = false;
        }
    }

    private string GenerateWaiterTabName(string waiterName, int waiterId, int excludeTabIndex)
    {
        var existingTabs = _orderTabs
            .Where((t, idx) => idx != excludeTabIndex && (t.WaiterId == waiterId || t.WaiterName.Equals(waiterName, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (existingTabs.Count == 0)
        {
            return waiterName;
        }

        for (int i = 2; i <= 100; i++)
        {
            string candidate = $"{waiterName} #{i}";
            if (!_orderTabs.Where((t, idx) => idx != excludeTabIndex).Any(t => t.Label.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }
        return $"{waiterName} #{existingTabs.Count + 1}";
    }

    private void OrderWaiterComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSwitchingTabs) return;
        if (_activeTabIndex < 0 || _activeTabIndex >= _orderTabs.Count) return;

        var tab = _orderTabs[_activeTabIndex];
        if (OrderWaiterComboBox.SelectedItem is Waiter waiter)
        {
            tab.WaiterId = waiter.Id;
            tab.WaiterName = waiter.Name;

            // Only auto-rename if not an existing historical order number
            if (!tab.EditingOrderId.HasValue || tab.Label.StartsWith("Order #") || tab.Label.StartsWith(waiter.Name))
            {
                tab.Label = GenerateWaiterTabName(waiter.Name, waiter.Id, _activeTabIndex);
            }

            OrderHeaderTitle.Text = tab.EditingOrderId.HasValue ? $"Edit {tab.Label}" : tab.Label;
            RenderOrderTabs();
        }
        else if (OrderWaiterComboBox.SelectedIndex == -1)
        {
            tab.WaiterId = null;
            tab.WaiterName = "";
            if (!tab.EditingOrderId.HasValue)
            {
                tab.Label = $"Order #{_activeTabIndex + 1}";
            }
            OrderHeaderTitle.Text = tab.EditingOrderId.HasValue ? $"Edit {tab.Label}" : tab.Label;
            RenderOrderTabs();
        }
    }

    private void SwitchToTab(int index)
    {
        if (index < 0 || index >= _orderTabs.Count || index == _activeTabIndex) return;
        SaveCurrentTabState();
        _activeTabIndex = index;
        ShowNewOrderPanel();
        RenderOrderTabs();

        _isSwitchingTabs = true;
        try
        {
            RestoreTabState();
        }
        finally
        {
            _isSwitchingTabs = false;
        }
    }

    public void ShortcutCloseTab()
    {
        if (_activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count)
        {
            CloseTab(_activeTabIndex);
        }
    }

    private async void CloseTab(int index)
    {
        if (index < 0 || index >= _orderTabs.Count) return;

        var tab = _orderTabs[index];

        string message;
        if (tab.EditingOrderId.HasValue)
        {
            int itemCount = tab.Items.Sum(i => i.Quantity);
            decimal total = tab.Items.Sum(i => i.Total);
            message = $"Are you sure you want to close order \"{tab.Label}\"?\n\nAny unsaved changes to this order ({itemCount} item(s) totalling {Fmt(total)}) will be discarded.";
        }
        else if (tab.Items.Count > 0)
        {
            int itemCount = tab.Items.Sum(i => i.Quantity);
            decimal total = tab.Items.Sum(i => i.Total);
            message = $"Are you sure you want to close order tab \"{tab.Label}\"?\n\nThis tab has {itemCount} item(s) totalling {Fmt(total)}.\nAll unsaved items on this tab will be lost.";
        }
        else
        {
            string waiterInfo = (!string.IsNullOrWhiteSpace(tab.WaiterName) && tab.WaiterName != "Select Waiter")
                ? $" assigned to {tab.WaiterName}"
                : "";
            message = $"Are you sure you want to close order tab \"{tab.Label}\"{waiterInfo}?";
        }

        bool confirmed = await App.Notifications!.ShowConfirmAsync("Close Order Tab", message);
        if (!confirmed) return;

        SaveCurrentTabState();

        _orderTabs.RemoveAt(index);

        if (_orderTabs.Count == 0)
        {
            _isSwitchingTabs = true;
            try
            {
                OrderTableNumber.Text = "";
                OrderNotes.Text = "";
                OrderWaiterComboBox.SelectedIndex = -1;
                RenderOrderItems();
                RenderOrderTabs();
            }
            finally
            {
                _isSwitchingTabs = false;
            }
            ShowWaiterPromptForNewTab(clearSelection: true);
            return;
        }

        if (_activeTabIndex >= _orderTabs.Count)
            _activeTabIndex = _orderTabs.Count - 1;
        else if (index < _activeTabIndex)
            _activeTabIndex--;
        else if (index == _activeTabIndex)
            _activeTabIndex = Math.Min(index, _orderTabs.Count - 1);

        RenderOrderTabs();

        _isSwitchingTabs = true;
        try
        {
            RestoreTabState();
        }
        finally
        {
            _isSwitchingTabs = false;
        }
    }

    private void SaveCurrentTabState()
    {
        if (_activeTabIndex < 0 || _activeTabIndex >= _orderTabs.Count) return;
        var tab = _orderTabs[_activeTabIndex];
        tab.TableNumber = OrderTableNumber.Text;
        tab.Notes = OrderNotes.Text;
        tab.WaiterId = (int?)OrderWaiterComboBox.SelectedValue;
        tab.WaiterName = (OrderWaiterComboBox.SelectedItem as Waiter)?.Name ?? "";
    }

    private void RestoreTabState()
    {
        if (_activeTabIndex < 0 || _activeTabIndex >= _orderTabs.Count) return;
        var tab = _orderTabs[_activeTabIndex];
        OrderTableNumber.Text = tab.TableNumber;
        OrderNotes.Text = tab.Notes;
        if (tab.WaiterId.HasValue)
            OrderWaiterComboBox.SelectedValue = tab.WaiterId.Value;
        else
            OrderWaiterComboBox.SelectedIndex = -1;
        OrderHeaderTitle.Text = tab.EditingOrderId.HasValue ? $"Edit {tab.Label}" : tab.Label;
        OrderHeaderSub.Text = tab.EditingOrderId.HasValue ? "Editing existing order" : "Add items from the menu";
        RenderOrderItems();
    }

    private List<OrderItemEntry> CurrentItems =>
        _activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count
            ? _orderTabs[_activeTabIndex].Items
            : new();

    private int? CurrentEditingOrderId
    {
        get => _activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count ? _orderTabs[_activeTabIndex].EditingOrderId : null;
        set { if (_activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count) _orderTabs[_activeTabIndex].EditingOrderId = value; }
    }

    private void RenderOrderTabs()
    {
        OrderTabsStrip.Children.Clear();

        for (int i = 0; i < _orderTabs.Count; i++)
        {
            var tab = _orderTabs[i];
            var isActive = i == _activeTabIndex;
            var idx = i;

            var tabGrid = new Grid();
            tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
            tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });

            var itemCount = tab.Items.Sum(x => x.Quantity);
            var label = itemCount > 0 ? $"{tab.Label} ({itemCount})" : tab.Label;

            var tabBtn = new Button
            {
                Content = label, FontSize = 12, FontWeight = FontWeights.Bold,
                Height = 36, Padding = new Thickness(16, 0, 8, 0),
                Background = isActive
                    ? new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22)) // Zillo POS Coral
                    : Brushes.White,
                Foreground = isActive ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5b)),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            tabBtn.Click += (s, _) => SwitchToTab(idx);
            Grid.SetColumn(tabBtn, 0);
            tabGrid.Children.Add(tabBtn);

            var closeBtn = new Button
            {
                Width = 24, Height = 24,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 4, 0),
                ToolTip = "Close tab"
            };
            closeBtn.Template = CreateCloseBtnTemplate(isActive);
            closeBtn.Click += (s, _) => CloseTab(idx);
            Grid.SetColumn(closeBtn, 1);
            tabGrid.Children.Add(closeBtn);

            var tabBorder = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = isActive
                    ? new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22))
                    : Brushes.White,
                BorderBrush = isActive
                    ? new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22))
                    : new SolidColorBrush(Color.FromRgb(0xe4, 0xe4, 0xe7)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(0, 0, 4, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Child = tabGrid
            };
            OrderTabsStrip.Children.Add(tabBorder);
        }
    }

    private ControlTemplate CreateCloseBtnTemplate(bool isActive)
    {
        var template = new ControlTemplate(typeof(Button));
        var factory = new FrameworkElementFactory(typeof(Border));
        factory.SetValue(Border.WidthProperty, 20.0);
        factory.SetValue(Border.HeightProperty, 20.0);
        factory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
        factory.SetValue(Border.BackgroundProperty, isActive
            ? new SolidColorBrush(Color.FromArgb(0x44, 0xff, 0xff, 0xff))
            : new SolidColorBrush(Color.FromRgb(0xf4, 0xf4, 0xf5)));
        var txt = new FrameworkElementFactory(typeof(TextBlock));
        txt.SetValue(TextBlock.TextProperty, "✕");
        txt.SetValue(TextBlock.FontSizeProperty, 11.0);
        txt.SetValue(TextBlock.FontWeightProperty, FontWeights.Bold);
        txt.SetValue(TextBlock.ForegroundProperty, isActive ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7a)));
        txt.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        txt.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        factory.AppendChild(txt);
        template.VisualTree = factory;
        return template;
    }

    // ─── MENU ITEMS ───

    private async void LoadMenuItems()
    {
        try
        {
            _allMenuItems = await App.InventoryService!.GetAllItemsAsync();
            _allSubCategories = await App.SubCategoryService!.GetAllAsync();

            // Default department is Lounge: all categories and products are available to POS operators
            _allowedCategories = null;

            BuildCategoryTabs();
            RenderMenuItems();
        }
        catch (Exception ex)
        {
            App.Logger?.LogError(ex, "Error loading menu");
            await App.Notifications!.ShowErrorAsync("Error", $"Error loading menu: {ex.Message}");
        }
    }

    private void BuildCategoryTabs()
    {
        MenuCategoryTabs.Children.Clear();

        // Get category tab size setting
        var catTabSize = (_settings?.CategoryTabSize ?? "medium").ToLowerInvariant();
        double tabHeight = catTabSize switch { "small" => 32, "large" => 48, "xlarge" => 56, _ => 38 };
        double tabFontSize = catTabSize switch { "small" => 11, "large" => 15, "xlarge" => 17, _ => 12.5 };
        var tabPadding = catTabSize switch { "small" => new Thickness(12, 4, 12, 4), "large" => new Thickness(22, 8, 22, 8), "xlarge" => new Thickness(26, 10, 26, 10), _ => new Thickness(16, 6, 16, 6) };

        // Only show 'All' button if the user has more than one category to choose from
        bool showAll = _allowedCategories == null || _allowedCategories.Count > 1;
        if (showAll)
        {
            var allBtn = new Button { Content = "All", Style = FindResource("CatTab") as Style, Height = tabHeight, FontSize = tabFontSize, Padding = tabPadding };
            SetCatTabActive(allBtn, _selectedCategory == "All");
            allBtn.Click += (s, _) => { _selectedCategory = "All"; _selectedSubCategory = "All"; HighlightCategoryTab(); BuildSubCategoryTabs(); RenderMenuItems(); };
            MenuCategoryTabs.Children.Add(allBtn);
        }
        else if (_selectedCategory == "All" && _allowedCategories?.Count > 0)
        {
            // Auto-select the only available category if "All" is no longer an option
            _selectedCategory = _allowedCategories.First();
        }

        var categories = _allMenuItems.Where(m => !string.IsNullOrEmpty(m.Category)).Select(m => m.Category!).Distinct().OrderBy(c => c);
        
        // Apply category authorization filter for the tab display
        if (_allowedCategories != null)
        {
            categories = categories.Where(c => _allowedCategories.Contains(c)).OrderBy(c => c);
        }

        foreach (var cat in categories)
        {
            var btn = new Button { Content = cat, Style = FindResource("CatTab") as Style, Height = tabHeight, FontSize = tabFontSize, Padding = tabPadding };
            var catCopy = cat;
            SetCatTabActive(btn, _selectedCategory == catCopy);
            btn.Click += (s, _) => 
            { 
                _selectedCategory = catCopy; 
                _selectedSubCategory = "All"; 
                HighlightCategoryTab(); 
                BuildSubCategoryTabs();
                RenderMenuItems(); 
            };
            MenuCategoryTabs.Children.Add(btn);
        }

        BuildSubCategoryTabs();
    }

    private void BuildSubCategoryTabs()
    {
        MenuSubCategoryTabs.Children.Clear();
        
        if (_selectedCategory == "All") 
        {
            SubCategoryScrollViewer.Visibility = Visibility.Collapsed;
            return;
        }

        var subCategories = _allMenuItems
            .Where(m => m.Category == _selectedCategory && !string.IsNullOrEmpty(m.SubCategory))
            .Select(m => m.SubCategory!)
            .ToList();

        // Add from formal sub-categories table
        var formalSubs = _allSubCategories
            .Where(sc => sc.Category?.Name == _selectedCategory)
            .Select(sc => sc.Name);
        
        foreach (var sub in formalSubs)
        {
            if (!subCategories.Contains(sub, StringComparer.OrdinalIgnoreCase))
                subCategories.Add(sub);
        }

        subCategories = subCategories.Distinct().OrderBy(c => c).ToList();

        if (subCategories.Count == 0)
        {
            SubCategoryScrollViewer.Visibility = Visibility.Collapsed;
            return;
        }

        SubCategoryScrollViewer.Visibility = Visibility.Visible;

        // Get category tab size setting (sub tabs are slightly smaller)
        var catTabSize = (_settings?.CategoryTabSize ?? "medium").ToLowerInvariant();
        double subHeight = catTabSize switch { "small" => 28, "large" => 38, "xlarge" => 44, _ => 32 };
        double subFontSize = catTabSize switch { "small" => 10, "large" => 13, "xlarge" => 15, _ => 11 };
        var subPadding = catTabSize switch { "small" => new Thickness(10, 3, 10, 3), "large" => new Thickness(18, 6, 18, 6), "xlarge" => new Thickness(22, 8, 22, 8), _ => new Thickness(14, 4, 14, 4) };

        var allBtn = new Button { Content = "All Types", Style = FindResource("CatTab") as Style, Height = subHeight, FontSize = subFontSize, Padding = subPadding, Margin = new Thickness(0,0,6,0) };
        SetCatTabActive(allBtn, _selectedSubCategory == "All");
        allBtn.Click += (s, _) => { _selectedSubCategory = "All"; HighlightSubCategoryTab(); RenderMenuItems(); };
        MenuSubCategoryTabs.Children.Add(allBtn);

        foreach (var sub in subCategories)
        {
            var btn = new Button { Content = sub, Style = FindResource("CatTab") as Style, Height = subHeight, FontSize = subFontSize, Padding = subPadding, Margin = new Thickness(0,0,6,0) };
            SetCatTabActive(btn, _selectedSubCategory == sub);
            var subCopy = sub;
            btn.Click += (s, _) => { _selectedSubCategory = subCopy; HighlightSubCategoryTab(); RenderMenuItems(); };
            MenuSubCategoryTabs.Children.Add(btn);
        }
    }

    private void HighlightSubCategoryTab()
    {
        foreach (Button btn in MenuSubCategoryTabs.Children)
        {
            var content = btn.Content?.ToString() ?? "";
            SetCatTabActive(btn, content == _selectedSubCategory || (content == "All Types" && _selectedSubCategory == "All"));
        }
    }

    private void HighlightCategoryTab()
    {
        foreach (Button btn in MenuCategoryTabs.Children)
        {
            var content = btn.Content?.ToString() ?? "";
            SetCatTabActive(btn, content == _selectedCategory);
        }
    }

    private void SetCatTabActive(Button btn, bool active)
    {
        if (active)
        {
            btn.Background = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22)); // Zillo Coral
            btn.Foreground = Brushes.White;
            btn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
        }
        else
        {
            btn.Background = Brushes.White;
            btn.Foreground = new SolidColorBrush(Color.FromRgb(0x52, 0x52, 0x5b));
            btn.BorderBrush = new SolidColorBrush(Color.FromRgb(0xe4, 0xe4, 0xe7));
        }
    }

    private static readonly Dictionary<string, ImageSource?> _imageCache = new(StringComparer.OrdinalIgnoreCase);

    public static void ClearImageCache() => _imageCache.Clear();

    public static ImageSource? GetImageSource(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (_imageCache.TryGetValue(path, out var cached)) return cached;

        try
        {
            var resolvedPath = InventoryView.ResolveImagePath(path);
            if (string.IsNullOrEmpty(resolvedPath) || !System.IO.File.Exists(resolvedPath))
            {
                _imageCache[path] = null;
                return null;
            }

            var fullPath = System.IO.Path.GetFullPath(resolvedPath);
            var bmp = new System.Windows.Media.Imaging.BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            _imageCache[path] = bmp;
            return bmp;
        }
        catch
        {
            _imageCache[path] = null;
            return null;
        }
    }

    private string? GetItemImagePath(int itemId)
    {
        return _allMenuItems.FirstOrDefault(m => m.Id == itemId)?.ImagePath;
    }

    private static string GetCategoryEmoji(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "🍽️";
        var n = name.ToLower();
        if (n.Contains("burger")) return "🍔";
        if (n.Contains("shawarma") || n.Contains("wrap")) return "🌯";
        if (n.Contains("noddle") || n.Contains("noodle") || n.Contains("spaghetti") || n.Contains("macaroni")) return "🍜";
        if (n.Contains("rice") || n.Contains("jollof")) return "🍚";
        if (n.Contains("soup") || n.Contains("egusi") || n.Contains("ogbono") || n.Contains("okra")) return "🍲";
        if (n.Contains("wine") || n.Contains("champagne") || n.Contains("rose") || n.Contains("brut")) return "🍾";
        if (n.Contains("drink") || n.Contains("coke") || n.Contains("fanta") || n.Contains("sprite") || n.Contains("water") || n.Contains("yoghurt") || n.Contains("malt")) return "🍹";
        if (n.Contains("fish") || n.Contains("chicken") || n.Contains("turkey") || n.Contains("beef") || n.Contains("wings") || n.Contains("goat") || n.Contains("gizzard") || n.Contains("grilled") || n.Contains("bole")) return "🍗";
        if (n.Contains("pie") || n.Contains("salad") || n.Contains("pack") || n.Contains("moi") || n.Contains("plantain") || n.Contains("yam")) return "🥧";
        return "🍽️";
    }

    private static Brush GetCategoryBrush(string? category)
    {
        var cat = (category ?? "").ToLower();
        if (cat.Contains("shawarma")) return new LinearGradientBrush(Color.FromRgb(0xf5, 0x9e, 0x0b), Color.FromRgb(0xd9, 0x77, 0x06), 45);
        if (cat.Contains("noodle")) return new LinearGradientBrush(Color.FromRgb(0xef, 0x44, 0x44), Color.FromRgb(0xb9, 0x1c, 0x1c), 45);
        if (cat.Contains("lounge")) return new LinearGradientBrush(Color.FromRgb(0x8b, 0x5c, 0xf6), Color.FromRgb(0x6d, 0x28, 0xd9), 45);
        if (cat.Contains("drink")) return new LinearGradientBrush(Color.FromRgb(0x0e, 0xa5, 0xe9), Color.FromRgb(0x02, 0x84, 0xc7), 45);
        if (cat.Contains("pastr")) return new LinearGradientBrush(Color.FromRgb(0xd9, 0x77, 0x06), Color.FromRgb(0xb4, 0x53, 0x09), 45);
        if (cat.Contains("barbecue")) return new LinearGradientBrush(Color.FromRgb(0xe1, 0x1d, 0x48), Color.FromRgb(0x9f, 0x12, 0x39), 45);
        return new LinearGradientBrush(Color.FromRgb(0xff, 0x78, 0x32), Color.FromRgb(0xdc, 0x3c, 0x14), 45);
    }

    private void RenderMenuItems()
    {
        MenuItemsPanel.Children.Clear();
        var searchText = MenuSearchBox.Text.Trim().ToLower();

        var items = _allMenuItems.AsEnumerable();
        
        if (_selectedSubCategory != "All")
        {
            items = items.Where(m => m.SubCategory == _selectedSubCategory);
        }
        else if (_selectedCategory != "All")
        {
            items = items.Where(m => m.Category == _selectedCategory);
        }
        else if (_allowedCategories != null)
        {
            items = items.Where(m => !string.IsNullOrEmpty(m.Category) && _allowedCategories.Contains(m.Category));
        }
        
        if (!string.IsNullOrEmpty(searchText))
            items = items.Where(m => m.Name.ToLower().Contains(searchText) || (m.Description?.ToLower().Contains(searchText) ?? false));

        foreach (var item in items)
        {
            var card = CreateMenuItemCard(item);
            MenuItemsPanel.Children.Add(card);
        }
    }

    private Border CreateMenuItemCard(InventoryItem item)
    {
        var cardSize = (_settings?.ProductCardSize ?? "medium").ToLowerInvariant();
        double cardWidth = cardSize switch
        {
            "small" => 170,
            "large" => 250,
            "xlarge" => 290,
            "xxlarge" => 340,
            "xxxlarge" => 390,
            _ => 215
        };
        double imageHeight = cardSize switch
        {
            "small" => 110,
            "large" => 165,
            "xlarge" => 195,
            "xxlarge" => 225,
            "xxxlarge" => 255,
            _ => 140
        };
        double autoFontSize = cardSize switch
        {
            "small" => 11.5,
            "large" => 15.0,
            "xlarge" => 16.5,
            "xxlarge" => 18.0,
            "xxxlarge" => 19.5,
            _ => 13.5
        };
        double titleFontSize = (_settings != null && _settings.ProductCardFontSize > 0)
            ? _settings.ProductCardFontSize
            : autoFontSize;

        FontWeight titleFontWeight = (_settings?.ProductCardFontWeight?.ToLowerInvariant()) switch
        {
            "normal" => FontWeights.Normal,
            "bold" => FontWeights.Bold,
            "extrabold" => FontWeights.ExtraBold,
            _ => FontWeights.SemiBold
        };

        double priceFontSize = cardSize switch
        {
            "small" => 12.0,
            "large" => 15.5,
            "xlarge" => 16.5,
            "xxlarge" => 18.0,
            "xxxlarge" => 19.5,
            _ => 14.0
        };
        double descFontSize = cardSize switch
        {
            "small" => 9.5,
            "large" => 11.5,
            "xlarge" => 12.0,
            "xxlarge" => 13.0,
            "xxxlarge" => 14.0,
            _ => 10.5
        };

        bool isDepleted = item.Quantity <= 0;

        var mainGrid = new Grid();
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(imageHeight) });
        mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // ─── ROW 0: PRODUCT IMAGE CONTAINER (Full-bleed Edge-to-Edge) ───
        var topBorder = new Border
        {
            Width = cardWidth,
            Height = imageHeight,
            CornerRadius = new CornerRadius(16, 16, 0, 0),
            BorderThickness = new Thickness(0, 0, 0, 1),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xf1, 0xf5, 0xf9)),
            ClipToBounds = true
        };

        var imgSrc = GetImageSource(item.ImagePath)
            ?? GetImageSource(Data.MenuSeedData.ResolveItemImagePath(item.Name, item.Category, item.SubCategory));

        var badgeGrid = new Grid
        {
            Width = cardWidth,
            Height = imageHeight
        };

        if (imgSrc != null)
        {
            topBorder.Background = new ImageBrush(imgSrc)
            {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
        }
        else
        {
            topBorder.Background = GetCategoryBrush(item.Category);
            badgeGrid.Children.Add(new TextBlock
            {
                Text = GetCategoryEmoji(item.Name),
                FontSize = cardSize switch { "small" => 36, "large" => 54, "xlarge" => 64, _ => 44 },
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        // Floating Stock Badge on Top Right
        var stockBadge = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 0),
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(8),
            Background = isDepleted
                ? new SolidColorBrush(Color.FromRgb(0xef, 0x44, 0x44))
                : new SolidColorBrush(Color.FromArgb(0xee, 0xff, 0xff, 0xff))
        };
        stockBadge.Child = new TextBlock
        {
            Text = isDepleted ? "DEPLETED (0)" : $"Stock: {item.Quantity}",
            FontSize = cardSize switch { "small" => 8.5, "large" => 10.5, "xlarge" => 11, _ => 9.5 },
            FontWeight = FontWeights.Bold,
            Foreground = isDepleted ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b))
        };
        badgeGrid.Children.Add(stockBadge);

        topBorder.Child = badgeGrid;
        Grid.SetRow(topBorder, 0);
        mainGrid.Children.Add(topBorder);

        // ─── ROW 1: DETAILS & ADD ACTION ───
        var contentStack = new StackPanel
        {
            Margin = new Thickness(cardSize switch { "small" => 10, "large" => 16, _ => 14 },
                                   cardSize switch { "small" => 10, "large" => 14, _ => 12 },
                                   cardSize switch { "small" => 10, "large" => 16, _ => 14 },
                                   cardSize switch { "small" => 10, "large" => 16, _ => 14 })
        };

        // Title
        contentStack.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontSize = titleFontSize,
            FontWeight = titleFontWeight,
            Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)),
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        // Description / Category
        var descText = !string.IsNullOrEmpty(item.Description)
            ? item.Description
            : (!string.IsNullOrEmpty(item.SubCategory) ? $"{item.Category} • {item.SubCategory}" : (item.Category ?? "Special Dish"));

        contentStack.Children.Add(new TextBlock
        {
            Text = descText,
            FontSize = descFontSize,
            Foreground = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7a)),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxHeight = cardSize switch { "small" => 24, "large" => 36, "xlarge" => 40, _ => 30 },
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        });

        // Bottom row: Price & + Add button
        var bottomGrid = new Grid { Margin = new Thickness(0, cardSize switch { "small" => 6, "large" => 12, _ => 10 }, 0, 0) };
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });

        var priceText = new TextBlock
        {
            Text = Fmt(item.CostPrice),
            FontSize = priceFontSize,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(priceText, 0);
        bottomGrid.Children.Add(priceText);

        if (isDepleted)
        {
            var soldOutText = new TextBlock
            {
                Text = "Sold Out",
                FontSize = cardSize switch { "small" => 10, "large" => 12, _ => 11 },
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0xa1, 0xa1, 0xaa)),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(soldOutText, 1);
            bottomGrid.Children.Add(soldOutText);
        }
        else
        {
            var addBtn = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22)), // Coral
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(cardSize switch { "small" => 10, "large" => 16, _ => 14 },
                                        cardSize switch { "small" => 4, "large" => 6, _ => 5 },
                                        cardSize switch { "small" => 10, "large" => 16, _ => 14 },
                                        cardSize switch { "small" => 4, "large" => 6, _ => 5 }),
                Cursor = System.Windows.Input.Cursors.Hand,
                Child = new TextBlock
                {
                    Text = "+ Add",
                    FontSize = cardSize switch { "small" => 10, "large" => 12.5, "xlarge" => 13.5, _ => 11.5 },
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White
                }
            };
            addBtn.PreviewMouseLeftButtonDown += (s, ev) =>
            {
                ev.Handled = true;
                AddMenuItemToOrder(item);
            };
            Grid.SetColumn(addBtn, 1);
            bottomGrid.Children.Add(addBtn);
        }

        contentStack.Children.Add(bottomGrid);
        Grid.SetRow(contentStack, 1);
        mainGrid.Children.Add(contentStack);

        var cardMargin = cardSize switch
        {
            "small" => new Thickness(0, 0, 10, 10),
            "large" => new Thickness(0, 0, 16, 16),
            "xlarge" => new Thickness(0, 0, 18, 18),
            _ => new Thickness(0, 0, 14, 14)
        };

        var card = new Border
        {
            Background = Brushes.White,
            CornerRadius = new CornerRadius(16),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xec, 0xec, 0xe8)),
            BorderThickness = new Thickness(1),
            Margin = cardMargin,
            Width = cardWidth,
            Cursor = isDepleted ? System.Windows.Input.Cursors.No : System.Windows.Input.Cursors.Hand,
            Opacity = isDepleted ? 0.65 : 1.0,
            Child = mainGrid,
            Tag = item
        };

        card.PreviewMouseLeftButtonDown += (s, _) => AddMenuItemToOrder(item);
        if (!isDepleted)
        {
            card.MouseEnter += (s, _) => card.BorderBrush = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
            card.MouseLeave += (s, _) => card.BorderBrush = new SolidColorBrush(Color.FromRgb(0xec, 0xec, 0xe8));
        }

        return card;
    }

    private void MenuSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) RenderMenuItems();
    }

    // ─── ORDER ITEMS MANAGEMENT ───

    private void AddMenuItemToOrder(InventoryItem item)
    {
        if (_orderTabs.Count == 0)
        {
            CreateNewOrderTab();
        }

        if (item.Quantity <= 0)
        {
            MessageBox.Show($"'{item.Name}' is depleted (0 in stock) and cannot be added to an order. Please restock in Inventory.",
                "Item Out of Stock", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var items = CurrentItems;
        var existing = items.FirstOrDefault(o => o.InventoryItemId == item.Id);
        if (existing != null)
        {
            if (existing.Quantity >= item.Quantity)
            {
                MessageBox.Show($"Cannot order more than available inventory ({item.Quantity} in stock for '{item.Name}').",
                    "Stock Limit Reached", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            existing.Quantity++;
        }
        else
        {
            items.Add(new OrderItemEntry
            {
                InventoryItemId = item.Id,
                Name = item.Name,
                Price = item.CostPrice,
                Quantity = 1,
                ImagePath = item.ImagePath
            });
        }
        RenderOrderItems();
        RenderOrderTabs();
    }

    private void RenderOrderItems()
    {
        var items = CurrentItems;
        OrderItemsPanel.Children.Clear();
        OrderEmptyState.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var entry in items)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 1) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) }); // Thumbnail
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); // Info
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }); // Stepper
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }); // Total
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) }); // Remove

            // Column 0: Thumbnail
            var thumbBorder = new Border
            {
                Width = 38, Height = 38, CornerRadius = new CornerRadius(8),
                ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(0xf4, 0xf4, 0xf5)),
                Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center
            };
            var thumbImg = GetImageSource(entry.ImagePath ?? GetItemImagePath(entry.InventoryItemId));
            if (thumbImg != null)
            {
                thumbBorder.Child = new Image { Source = thumbImg, Stretch = Stretch.UniformToFill };
            }
            else
            {
                thumbBorder.Child = new TextBlock
                {
                    Text = GetCategoryEmoji(entry.Name), FontSize = 18,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
            }
            Grid.SetColumn(thumbBorder, 0);
            row.Children.Add(thumbBorder);

            // Column 1: Item info
            var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            infoStack.Children.Add(new TextBlock
            {
                Text = entry.Name, FontSize = 13, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            infoStack.Children.Add(new TextBlock
            {
                Text = $"{Fmt(entry.Price)} each", FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7a)),
                Margin = new Thickness(0, 1, 0, 0)
            });
            Grid.SetColumn(infoStack, 1);
            row.Children.Add(infoStack);

            // Column 2: Quantity controls
            var qtyPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            var minusBtn = new Button
            {
                Content = "−", Width = 26, Height = 26, FontSize = 13, FontWeight = FontWeights.Bold,
                Background = new SolidColorBrush(Color.FromRgb(0xf4, 0xf4, 0xf5)),
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)),
                BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                Tag = entry
            };
            minusBtn.Click += DecreaseQty_Click;
            qtyPanel.Children.Add(minusBtn);

            qtyPanel.Children.Add(new TextBlock
            {
                Text = entry.Quantity.ToString(), FontSize = 13, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)),
                Width = 26, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            });

            var plusBtn = new Button
            {
                Content = "＋", Width = 26, Height = 26, FontSize = 11, FontWeight = FontWeights.Bold,
                Background = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                Tag = entry
            };
            plusBtn.Click += IncreaseQty_Click;
            qtyPanel.Children.Add(plusBtn);
            Grid.SetColumn(qtyPanel, 2);
            row.Children.Add(qtyPanel);

            // Column 3: Line total
            var totalText = new TextBlock
            {
                Text = Fmt(entry.Total), FontSize = 13, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x18, 0x1b)),
                VerticalAlignment = VerticalAlignment.Center, Width = 65, TextAlignment = TextAlignment.Right
            };
            Grid.SetColumn(totalText, 3);
            row.Children.Add(totalText);

            // Column 4: Remove button
            var removeBtn = new Button
            {
                Content = "✕", FontSize = 11, FontWeight = FontWeights.Bold,
                Width = 24, Height = 24, Padding = new Thickness(0),
                Background = new SolidColorBrush(Color.FromRgb(0xfe, 0xf2, 0xf2)),
                Foreground = new SolidColorBrush(Color.FromRgb(0xef, 0x44, 0x44)),
                BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0),
                ToolTip = "Remove item", Tag = entry
            };
            removeBtn.Click += RemoveItem_Click;
            Grid.SetColumn(removeBtn, 4);
            row.Children.Add(removeBtn);

            var itemBorder = new Border
            {
                Background = Brushes.White, Padding = new Thickness(14, 10, 14, 10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0xf4, 0xf4, 0xf5)),
                BorderThickness = new Thickness(0, 0, 0, 1), Child = row
            };
            OrderItemsPanel.Children.Add(itemBorder);
        }

        UpdateTotals();
    }

    private void IncreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is OrderItemEntry entry)
        {
            var inv = _allMenuItems.FirstOrDefault(i => i.Id == entry.InventoryItemId);
            if (inv != null && entry.Quantity >= inv.Quantity)
            {
                MessageBox.Show($"Cannot order more than available stock ({inv.Quantity} in stock for '{entry.Name}').",
                    "Stock Limit Reached", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            entry.Quantity++;
            RenderOrderItems();
            RenderOrderTabs();
        }
    }

    private void DecreaseQty_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is OrderItemEntry entry)
        {
            entry.Quantity--;
            if (entry.Quantity <= 0)
                CurrentItems.Remove(entry);
            RenderOrderItems();
            RenderOrderTabs();
        }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is OrderItemEntry entry)
        {
            CurrentItems.Remove(entry);
            RenderOrderItems();
            RenderOrderTabs();
        }
    }

    private void UpdateTotals()
    {
        var items = CurrentItems;
        var subtotal = items.Sum(i => i.Total);
        var count = items.Sum(i => i.Quantity);
        SubtotalText.Text = Fmt(subtotal);
        ItemCountText.Text = count.ToString();
        TotalText.Text = Fmt(subtotal);
    }

    private async void ClearOrder_Click(object sender, RoutedEventArgs e)
    {
        var items = CurrentItems;
        if (items.Count == 0) return;
        bool confirmed = await App.Notifications!.ShowConfirmAsync("Clear Order",
            "Clear all items from this order?");
        if (!confirmed) return;

        items.Clear();
        CurrentEditingOrderId = null;
        OrderTableNumber.Text = "";
        OrderNotes.Text = "";
        if (_activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count)
        {
            var tab = _orderTabs[_activeTabIndex];
            OrderHeaderTitle.Text = tab.Label;
        }
        else
        {
            OrderHeaderTitle.Text = "New Order";
        }
        OrderHeaderSub.Text = "Add items from the menu";
        RenderOrderItems();
        RenderOrderTabs();
    }

    // ─── PLACE / SAVE ORDER ───

    private string _selectedPaymentMethod = "";
    private bool _paymentFromHistory = false;
    private decimal _paymentTotal = 0;

    private void PlaceOrder_Click(object sender, RoutedEventArgs e)
    {
        var items = CurrentItems;
        if (items.Count == 0)
        {
            MessageBox.Show("Please add at least one item to the order.", "Empty Order", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (OrderWaiterComboBox.SelectedItem == null && string.IsNullOrWhiteSpace(OrderWaiterComboBox.Text))
        {
            ShowWaiterPromptForNewTab();
            return;
        }

        // Show payment overlay
        var total = items.Sum(i => i.Total);
        _paymentTotal = total;
        _paymentFromHistory = false;
        PaymentTotalText.Text = Fmt(total);
        _selectedPaymentMethod = "";
        ConfirmPaymentBtn.IsEnabled = false;
        CashAmountPanel.Visibility = Visibility.Collapsed;
        SplitAmountPanel.Visibility = Visibility.Collapsed;
        ChangePanel.Visibility = Visibility.Collapsed;
        AmountReceivedBox.Text = "";
        ResetPaymentMethodHighlights();
        ApplyPaymentMethodVisibility();
        PaymentOverlay.Visibility = Visibility.Visible;
    }

    private void ApplyPaymentMethodVisibility()
    {
        var enabled = (_settings.EnabledPaymentMethods ?? "cash,transfer,pos,cash_transfer,cash_pos")
            .Split(',', StringSplitOptions.TrimEntries);
        PayCash.Visibility = enabled.Contains("cash") ? Visibility.Visible : Visibility.Collapsed;
        PayTransfer.Visibility = enabled.Contains("transfer") ? Visibility.Visible : Visibility.Collapsed;
        PayPOS.Visibility = enabled.Contains("pos") ? Visibility.Visible : Visibility.Collapsed;
        PayCashTransfer.Visibility = enabled.Contains("cash_transfer") ? Visibility.Visible : Visibility.Collapsed;
        PayCashPOS.Visibility = enabled.Contains("cash_pos") ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PrintBill_Click(object sender, RoutedEventArgs e)
    {
        var items = CurrentItems;
        if (items.Count == 0)
        {
            MessageBox.Show("Please add at least one item to print a bill.", "Empty Order", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var tabLabel = _activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count ? _orderTabs[_activeTabIndex].Label : "Order";
        var dummyOrder = new Order
        {
            OrderNumber = tabLabel,
            TableNumber = OrderTableNumber.Text.Trim(),
            WaiterName = (OrderWaiterComboBox.SelectedItem as Waiter)?.Name ?? "",
            Total = items.Sum(i => i.Total),
            CreatedAt = DateTime.Now
        };
        PrintReceipt(dummyOrder, items, "Unpaid Customer Bill");
    }

    private async void SaveDraft_Click(object sender, RoutedEventArgs e)
    {
        var items = CurrentItems;
        if (items.Count == 0)
        {
            MessageBox.Show("Please add at least one item.", "Empty Order", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            int? tableId = null;
            if (int.TryParse(OrderTableNumber.Text.Trim(), out var tid)) tableId = tid;

            if (_activeTabIndex < 0 || _activeTabIndex >= _orderTabs.Count) return;
            var tab = _orderTabs[_activeTabIndex];

            if (CurrentEditingOrderId.HasValue)
            {
                var order = await App.OrderService!.GetOrderAsync(CurrentEditingOrderId.Value);
                if (order == null) return;
                order.TableId = tableId;
                order.TableNumber = OrderTableNumber.Text.Trim();
                order.WaiterId = (int?)OrderWaiterComboBox.SelectedValue;
                order.WaiterName = (OrderWaiterComboBox.SelectedItem as Waiter)?.Name ?? "";
                order.Notes = OrderNotes.Text.Trim();
                order.Total = items.Sum(i => i.Total);
                order.Items.Clear();
                foreach (var entry in items)
                {
                    order.Items.Add(new OrderItem
                    {
                        InventoryItemId = entry.InventoryItemId,
                        Quantity = entry.Quantity,
                        Price = entry.Price,
                        ImagePath = entry.ImagePath ?? GetItemImagePath(entry.InventoryItemId)
                    });
                }
                await App.OrderService.UpdateOrderAsync(order);
                tab.EditingOrderId = order.Id;
                OrderHeaderTitle.Text = $"Edit {tab.Label}";
                OrderHeaderSub.Text = $"Draft updated at {DateTime.Now:HH:mm:ss} • Tab remains open";
                RenderOrderTabs();
                MessageBox.Show($"Draft for '{tab.Label}' updated successfully! Tab remains open.", "Draft Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                var orderNumber = GenerateOrderNumber();
                var order = new Order
                {
                    OrderNumber = orderNumber,
                    TableId = tableId,
                    TableNumber = OrderTableNumber.Text.Trim(),
                    UserId = App.CurrentUser?.Id,
                    WaiterId = (int?)OrderWaiterComboBox.SelectedValue,
                    WaiterName = (OrderWaiterComboBox.SelectedItem as Waiter)?.Name ?? "",
                    Status = "pending",
                    Notes = OrderNotes.Text.Trim(),
                    Total = items.Sum(i => i.Total)
                };
                foreach (var entry in items)
                {
                    order.Items.Add(new OrderItem
                    {
                        InventoryItemId = entry.InventoryItemId,
                        Quantity = entry.Quantity,
                        Price = entry.Price,
                        ImagePath = entry.ImagePath ?? GetItemImagePath(entry.InventoryItemId)
                    });
                }
                var created = await App.OrderService!.CreateOrderAsync(order);
                tab.EditingOrderId = created.Id;
                CurrentEditingOrderId = created.Id;
                OrderHeaderTitle.Text = $"Edit {tab.Label}";
                OrderHeaderSub.Text = $"Draft saved (#{orderNumber}) • Tab remains open";
                RenderOrderTabs();
                MessageBox.Show($"Draft for '{tab.Label}' saved (#{orderNumber})! Tab remains open.", "Draft Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            var msg = ex.InnerException?.Message ?? ex.Message;
            MessageBox.Show($"Error: {msg}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ResetCurrentTab()
    {
        if (_activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count)
        {
            var tab = _orderTabs[_activeTabIndex];
            tab.Items.Clear();
            tab.EditingOrderId = null;
            tab.TableNumber = "";
            tab.Notes = "";
            tab.WaiterId = null;
            tab.WaiterName = "";
        }
        OrderTableNumber.Text = "";
        OrderNotes.Text = "";
        _isSwitchingTabs = true;
        try
        {
            OrderWaiterComboBox.SelectedIndex = -1;
        }
        finally
        {
            _isSwitchingTabs = false;
        }
        if (_activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count)
            OrderHeaderTitle.Text = _orderTabs[_activeTabIndex].Label;
        else
            OrderHeaderTitle.Text = "New Order";
        OrderHeaderSub.Text = "Add items from the menu";
        RenderOrderItems();
        RenderOrderTabs();
    }

    private void ClosePaidTab(int index)
    {
        if (index >= 0 && index < _orderTabs.Count)
        {
            _orderTabs.RemoveAt(index);
        }

        if (_orderTabs.Count == 0)
        {
            // All tabs completed and closed! Reset form fields cleanly
            _isSwitchingTabs = true;
            try
            {
                OrderTableNumber.Text = "";
                OrderNotes.Text = "";
                OrderWaiterComboBox.SelectedIndex = -1;
                RenderOrderItems();
                RenderOrderTabs();
            }
            finally
            {
                _isSwitchingTabs = false;
            }

            // Prompt operator to select the waiter for the next customer order
            ShowWaiterPromptForNewTab(clearSelection: true);
            return;
        }

        // Switch to the next remaining tab
        if (_activeTabIndex >= _orderTabs.Count)
            _activeTabIndex = _orderTabs.Count - 1;
        else if (index < _activeTabIndex)
            _activeTabIndex--;
        else if (index == _activeTabIndex)
            _activeTabIndex = Math.Min(index, _orderTabs.Count - 1);

        RenderOrderTabs();

        _isSwitchingTabs = true;
        try
        {
            RestoreTabState();
        }
        finally
        {
            _isSwitchingTabs = false;
        }
    }

    private string GenerateOrderNumber()
    {
        var tabLabel = _activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count ? _orderTabs[_activeTabIndex].Label : "Order";
        return $"{tabLabel}-{DateTime.Now:HHmmss}";
    }

    // ─── ORDER HISTORY ───

    private List<Order> _allOrders = new();
    private HashSet<int> _selectedOrderIds = new();
    private string _dateFilter = "today"; // "all", "today", "yesterday", "range"
    private bool _isAdmin = false;

    private async void LoadOrderHistory()
    {
        try
        {
            var allOrders = await App.OrderService!.GetAllOrdersAsync();

            // Non-admin users only see their own orders
            var roles = (App.CurrentUser?.Role ?? "").ToLower();
            _isAdmin = roles.Contains("admin") || roles.Contains("developer");

            _allOrders = _isAdmin
                ? allOrders
                : allOrders.Where(o => o.UserId == App.CurrentUser?.Id).ToList();

            _selectedOrderIds.Clear();
            SelectAllOrders.IsChecked = false;
            // Hide select-all and delete for non-admins
            SelectAllOrders.Visibility = _isAdmin ? Visibility.Visible : Visibility.Collapsed;
            UpdateDeleteSelectedButton();
            SetDateFilterActive(_dateFilter);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error loading orders: {RestaurantManager.Services.ExceptionHelper.FormatDetailedMessage(ex)}");
        }
    }

    private void RenderOrderHistory()
    {
        OrderHistoryList.Children.Clear();

        var searchText = OrderSearchBox.Text.Trim().ToLower();
        var statusFilter = (HistoryStatusFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All Orders";

        var orders = _allOrders.AsEnumerable();

        if (statusFilter != "All Orders")
            orders = orders.Where(o => string.Equals(o.Status, statusFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(searchText))
            orders = orders.Where(o => (o.OrderNumber ?? "").ToLower().Contains(searchText)
                || (o.Notes?.ToLower().Contains(searchText) ?? false)
                || o.TableId?.ToString().Contains(searchText) == true);

        // Date filtering
        var today = DateTime.Today;
        switch (_dateFilter)
        {
            case "today":
                orders = orders.Where(o => o.CreatedAt.Date == today);
                break;
            case "yesterday":
                orders = orders.Where(o => o.CreatedAt.Date == today.AddDays(-1));
                break;
            case "range":
                if (DateFrom.SelectedDate.HasValue)
                    orders = orders.Where(o => o.CreatedAt.Date >= DateFrom.SelectedDate.Value.Date);
                if (DateTo.SelectedDate.HasValue)
                    orders = orders.Where(o => o.CreatedAt.Date <= DateTo.SelectedDate.Value.Date);
                break;
        }

        var filtered = orders.ToList();
        OrderCountText.Text = $"{filtered.Count} order(s)";

        foreach (var order in filtered)
        {
            var card = CreateOrderHistoryCard(order);
            OrderHistoryList.Children.Add(card);
        }

        if (filtered.Count == 0)
        {
            OrderHistoryList.Children.Add(new TextBlock
            {
                Text = "No orders found", FontSize = 14, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xa3, 0xb8)),
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 40, 0, 0)
            });
        }
    }

    private Border CreateOrderHistoryCard(Order order)
    {
        var headerGrid = new Grid();
        int col = 0;

        // Column: Checkbox (admin only)
        if (_isAdmin)
        {
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
            var cb = new CheckBox
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Tag = order.Id,
                IsChecked = _selectedOrderIds.Contains(order.Id)
            };
            cb.Checked += OrderCheckbox_Changed;
            cb.Unchecked += OrderCheckbox_Changed;
            Grid.SetColumn(cb, col);
            headerGrid.Children.Add(cb);
            col++;
        }

        // Column: Status icon
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });

        // Status icon
        var (statusColor, statusBg, statusIcon) = GetStatusStyle(order.Status);

        var iconBorder = new Border
        {
            Width = 42, Height = 42, CornerRadius = new CornerRadius(12),
            Background = new SolidColorBrush(statusBg),
            Margin = new Thickness(0, 0, 14, 0),
            Child = new TextBlock { Text = statusIcon, FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
        };
        Grid.SetColumn(iconBorder, col);
        headerGrid.Children.Add(iconBorder);
        col++;

        // Column: Order info (star width)
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal };
        titleRow.Children.Add(new TextBlock
        {
            Text = $"#{order.OrderNumber}", FontSize = 15, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x0f, 0x17, 0x2a)), Margin = new Thickness(0, 0, 10, 0)
        });

        var statusBadge = new Border
        {
            Background = new SolidColorBrush(statusBg), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = order.Status.ToUpper(), FontSize = 9, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(statusColor)
            }
        };
        titleRow.Children.Add(statusBadge);
        infoStack.Children.Add(titleRow);

        var userName = order.User?.Name ?? "Unknown";
        var detailText = $"By: {userName}  •  Table: {(order.TableId?.ToString() ?? "—")}  •  {order.Items.Count} item(s)  •  {order.CreatedAt:MMM dd, HH:mm}";
        infoStack.Children.Add(new TextBlock { Text = detailText, FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xa3, 0xb8)), Margin = new Thickness(0, 3, 0, 0) });
        Grid.SetColumn(infoStack, col);
        headerGrid.Children.Add(infoStack);
        col++;

        // Column: Total
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        var totalStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
        totalStack.Children.Add(new TextBlock { Text = "TOTAL", FontSize = 9, Foreground = new SolidColorBrush(Color.FromRgb(0x94, 0xa3, 0xb8)), FontWeight = FontWeights.Bold });
        totalStack.Children.Add(new TextBlock
        {
            Text = Fmt(order.Total), FontSize = 16, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x22, 0xc5, 0x5e))
        });
        Grid.SetColumn(totalStack, col);
        headerGrid.Children.Add(totalStack);
        col++;

        // Column: Action buttons
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        var actionsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var viewBtn = new Button
        {
            Content = order.Status == "completed" ? "👁" : "✏", FontSize = 14, Width = 38, Height = 38, Padding = new Thickness(0),
            Background = new SolidColorBrush(Color.FromRgb(0xf0, 0xf4, 0xff)),
            BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
            Tag = order, ToolTip = order.Status == "completed" ? "View / Print" : "View / Edit", Margin = new Thickness(0, 0, 6, 0)
        };
        viewBtn.Click += ViewOrder_Click;
        actionsPanel.Children.Add(viewBtn);

        // Delete button (admin only)
        if (_isAdmin)
        {
            var delBtn = new Button
            {
                Content = "🗑", FontSize = 14, Width = 38, Height = 38, Padding = new Thickness(0),
                Background = new SolidColorBrush(Color.FromRgb(0xfe, 0xf2, 0xf2)),
                BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                Tag = order.Id, ToolTip = "Delete order"
            };
            delBtn.Click += DeleteOrder_Click;
            actionsPanel.Children.Add(delBtn);
        }

        Grid.SetColumn(actionsPanel, col);
        headerGrid.Children.Add(actionsPanel);

        return new Border
        {
            Background = Brushes.White, CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18, 14, 18, 14), Margin = new Thickness(0, 0, 0, 8),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xe2, 0xe8, 0xf0)),
            BorderThickness = new Thickness(1), Child = headerGrid
        };
    }

    private (Color fg, Color bg, string icon) GetStatusStyle(string status) => status.ToLower() switch
    {
        "pending" => (Color.FromRgb(0xf5, 0x9e, 0x0b), Color.FromRgb(0xff, 0xf7, 0xed), "⏳"),
        "preparing" => (Color.FromRgb(0x38, 0xbd, 0xf8), Color.FromRgb(0xf0, 0xf9, 0xff), "👨‍🍳"),
        "ready" => (Color.FromRgb(0x22, 0xc5, 0x5e), Color.FromRgb(0xf0, 0xfd, 0xf4), "✅"),
        "completed" => (Color.FromRgb(0x64, 0x74, 0x8b), Color.FromRgb(0xf1, 0xf5, 0xf9), "✓"),
        "cancelled" => (Color.FromRgb(0xef, 0x44, 0x44), Color.FromRgb(0xfe, 0xf2, 0xf2), "❌"),
        _ => (Color.FromRgb(0x64, 0x74, 0x8b), Color.FromRgb(0xf1, 0xf5, 0xf9), "📋")
    };

    private void OrderSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) RenderOrderHistory();
    }

    private void HistoryStatusFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RenderOrderHistory();
    }

    // ─── DATE FILTERS ───

    private void SetDateFilterActive(string filter)
    {
        _dateFilter = filter;
        var activeColor = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
        var inactiveColor = new SolidColorBrush(Color.FromRgb(0xf1, 0xf5, 0xf9));
        var activeFg = Brushes.White;
        var inactiveFg = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8b));

        DateFilterAll.Background = filter == "all" ? activeColor : inactiveColor;
        DateFilterAll.Foreground = filter == "all" ? activeFg : inactiveFg;
        DateFilterToday.Background = filter == "today" ? activeColor : inactiveColor;
        DateFilterToday.Foreground = filter == "today" ? activeFg : inactiveFg;
        DateFilterYesterday.Background = filter == "yesterday" ? activeColor : inactiveColor;
        DateFilterYesterday.Foreground = filter == "yesterday" ? activeFg : inactiveFg;
        DateFilterRange.Background = filter == "range" ? activeColor : inactiveColor;
        DateFilterRange.Foreground = filter == "range" ? activeFg : inactiveFg;

        DateRangePickers.Visibility = filter == "range" ? Visibility.Visible : Visibility.Collapsed;

        if (IsLoaded) RenderOrderHistory();
    }

    private void DateFilterAll_Click(object sender, RoutedEventArgs e) => SetDateFilterActive("all");
    private void DateFilterToday_Click(object sender, RoutedEventArgs e) => SetDateFilterActive("today");
    private void DateFilterYesterday_Click(object sender, RoutedEventArgs e) => SetDateFilterActive("yesterday");
    private void DateFilterRange_Click(object sender, RoutedEventArgs e) => SetDateFilterActive("range");

    private void DateRange_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && _dateFilter == "range") RenderOrderHistory();
    }

    // ─── VIEW / EDIT ORDER DETAIL ───

    private Order? _detailOrder;

    private void ViewOrder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not Order order) return;
        ShowOrderDetail(order);
    }

    private void ShowOrderDetail(Order order)
    {
        _detailOrder = order;
        DetailTitle.Text = $"Order #{order.OrderNumber}";
        DetailSubtitle.Text = $"Created: {order.CreatedAt:MMM dd, yyyy HH:mm}";
        DetailTable.Text = order.TableId?.ToString() ?? "";
        DetailNotes.Text = order.Notes ?? "";
        DetailTotal.Text = Fmt(order.Total);
        DetailStatus.Text = "";

        // Set status combo
        foreach (ComboBoxItem item in DetailStatusCombo.Items)
        {
            if (item.Content?.ToString() == order.Status)
            {
                DetailStatusCombo.SelectedItem = item;
                break;
            }
        }

        // Render items
        DetailItemsList.Children.Clear();
        foreach (var item in order.Items)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };

            var nameText = new TextBlock
            {
                Text = $"{item.InventoryItem?.Name ?? $"Item #{item.InventoryItemId}"} × {item.Quantity}",
                FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55))
            };
            row.Children.Add(nameText);

            var priceText = new TextBlock
            {
                Text = Fmt(item.Price * item.Quantity), FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x0f, 0x17, 0x2a)),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            row.Children.Add(priceText);

            var itemBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xf8, 0xfa, 0xfc)),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 12, 8),
                Child = row
            };
            DetailItemsList.Children.Add(itemBorder);
        }

        // Configure buttons and fields based on status
        var isPending = order.Status == "pending";
        var isCompleted = order.Status == "completed";
        DetailPayBtn.Visibility = isPending ? Visibility.Visible : Visibility.Collapsed;
        DetailPrintBtn.Visibility = isCompleted ? Visibility.Visible : Visibility.Collapsed;
        DetailSaveBtn.Visibility = isCompleted ? Visibility.Collapsed : Visibility.Visible;
        DetailTable.IsReadOnly = isCompleted;
        DetailNotes.IsReadOnly = isCompleted;
        DetailStatusCombo.IsEnabled = !isCompleted;
        DetailTable.Opacity = isCompleted ? 0.6 : 1;
        DetailNotes.Opacity = isCompleted ? 0.6 : 1;
        DetailStatusCombo.Opacity = isCompleted ? 0.6 : 1;

        OrderDetailOverlay.Visibility = Visibility.Visible;
    }

    private void CloseOrderDetail_Click(object sender, RoutedEventArgs e)
    {
        OrderDetailOverlay.Visibility = Visibility.Collapsed;
        _detailOrder = null;
    }

    private void PrintFromHistory_Click(object sender, RoutedEventArgs e)
    {
        if (_detailOrder == null) return;

        var items = _detailOrder.Items?.Select(oi => new OrderItemEntry
        {
            InventoryItemId = oi.InventoryItemId ?? 0,
            Name = oi.InventoryItem?.Name ?? "Item",
            Price = oi.Price,
            Quantity = oi.Quantity
        }).ToList() ?? new List<OrderItemEntry>();

        var paymentMethod = _detailOrder.PaymentMethod ?? "cash";
        PrintReceipt(_detailOrder, items, paymentMethod);
    }

    private void PayNow_Click(object sender, RoutedEventArgs e)
    {
        if (_detailOrder == null) return;

        // Save any pending changes first
        int? tableId = null;
        if (int.TryParse(DetailTable.Text.Trim(), out var tid)) tableId = tid;
        _detailOrder.TableId = tableId;
        _detailOrder.Notes = DetailNotes.Text.Trim();

        _paymentTotal = _detailOrder.Total;
        _paymentFromHistory = true;
        _selectedPaymentMethod = "";
        ConfirmPaymentBtn.IsEnabled = false;
        CashAmountPanel.Visibility = Visibility.Collapsed;
        SplitAmountPanel.Visibility = Visibility.Collapsed;
        ChangePanel.Visibility = Visibility.Collapsed;
        AmountReceivedBox.Text = "";
        ResetPaymentMethodHighlights();
        PaymentTotalText.Text = Fmt(_detailOrder.Total);
        OrderDetailOverlay.Visibility = Visibility.Collapsed;
        ApplyPaymentMethodVisibility();
        PaymentOverlay.Visibility = Visibility.Visible;
    }

    private async void UpdateOrder_Click(object sender, RoutedEventArgs e)
    {
        if (_detailOrder == null) return;

        try
        {
            var newStatus = (DetailStatusCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? _detailOrder.Status;
            int? tableId = null;
            if (int.TryParse(DetailTable.Text.Trim(), out var tid)) tableId = tid;

            _detailOrder.TableId = tableId;
            _detailOrder.Notes = DetailNotes.Text.Trim();

            // If status is being set to completed, show payment overlay
            if (newStatus == "completed" && _detailOrder.Status != "completed")
            {
                _detailOrder.Status = newStatus;
                _paymentTotal = _detailOrder.Total;
                _paymentFromHistory = true;
                _selectedPaymentMethod = "";
                ConfirmPaymentBtn.IsEnabled = false;
                CashAmountPanel.Visibility = Visibility.Collapsed;
                SplitAmountPanel.Visibility = Visibility.Collapsed;
                ChangePanel.Visibility = Visibility.Collapsed;
                AmountReceivedBox.Text = "";
                ResetPaymentMethodHighlights();
                PaymentTotalText.Text = Fmt(_detailOrder.Total);
                OrderDetailOverlay.Visibility = Visibility.Collapsed;
                ApplyPaymentMethodVisibility();
                PaymentOverlay.Visibility = Visibility.Visible;
                return;
            }

            _detailOrder.Status = newStatus;
            await App.OrderService!.UpdateOrderAsync(_detailOrder);

            // Hide the overlay and load order back into new order area
            OrderDetailOverlay.Visibility = Visibility.Collapsed;

            CurrentEditingOrderId = _detailOrder.Id;
            OrderTableNumber.Text = _detailOrder.TableId?.ToString() ?? "";
            OrderNotes.Text = _detailOrder.Notes ?? "";

            if (_activeTabIndex >= 0 && _activeTabIndex < _orderTabs.Count)
            {
                var tab = _orderTabs[_activeTabIndex];
                tab.Label = $"Edit #{_detailOrder.OrderNumber}";
                tab.EditingOrderId = _detailOrder.Id;
                tab.WaiterId = _detailOrder.WaiterId;
                tab.WaiterName = _detailOrder.WaiterName ?? "";
            }

            _isSwitchingTabs = true;
            try
            {
                if (_detailOrder.WaiterId.HasValue)
                    OrderWaiterComboBox.SelectedValue = _detailOrder.WaiterId.Value;
                else
                    OrderWaiterComboBox.SelectedIndex = -1;
            }
            finally
            {
                _isSwitchingTabs = false;
            }
            
            CurrentItems.Clear();
            foreach (var item in _detailOrder.Items)
            {
                CurrentItems.Add(new OrderItemEntry
                {
                    InventoryItemId = item.InventoryItemId ?? 0,
                    Name = item.InventoryItem?.Name ?? "Item",
                    Price = item.Price,
                    Quantity = item.Quantity
                });
            }

            OrderHeaderTitle.Text = $"Edit Order #{_detailOrder.OrderNumber}";
            OrderHeaderSub.Text = "Modify items and save";
            
            RenderOrderItems();

            // Make the new order panel the active screen
            ShowNewOrderPanel();
            RenderOrderTabs();
        }
        catch (Exception ex)
        {
            DetailStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xef, 0x44, 0x44));
            DetailStatus.Text = $"Error: {ex.Message}";
        }
    }

    // ─── DELETE ORDER ───

    private async void DeleteOrder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not int orderId) return;

        if (MessageBox.Show("Delete this order? This cannot be undone.", "Confirm Delete",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        try
        {
            await App.OrderService!.DeleteOrderAsync(orderId);
            LoadOrderHistory();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error: {RestaurantManager.Services.ExceptionHelper.FormatDetailedMessage(ex)}", "Delete Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OrderCheckbox_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox cb || cb.Tag is not int orderId) return;
        if (cb.IsChecked == true)
            _selectedOrderIds.Add(orderId);
        else
            _selectedOrderIds.Remove(orderId);
        UpdateDeleteSelectedButton();
    }

    private void SelectAllOrders_Click(object sender, RoutedEventArgs e)
    {
        bool selectAll = SelectAllOrders.IsChecked == true;
        _selectedOrderIds.Clear();

        if (selectAll)
        {
            var searchText = OrderSearchBox.Text.Trim().ToLower();
            var statusFilter = (HistoryStatusFilter.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All Orders";
            var orders = _allOrders.AsEnumerable();
            if (statusFilter != "All Orders")
                orders = orders.Where(o => string.Equals(o.Status, statusFilter, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(searchText))
                orders = orders.Where(o => (o.OrderNumber ?? "").ToLower().Contains(searchText)
                    || (o.Notes?.ToLower().Contains(searchText) ?? false)
                    || o.TableId?.ToString().Contains(searchText) == true);
            foreach (var o in orders)
                _selectedOrderIds.Add(o.Id);
        }

        // Update all visible checkboxes
        foreach (var child in OrderHistoryList.Children)
        {
            if (child is Border card && card.Child is Grid grid)
            {
                foreach (var element in grid.Children)
                {
                    if (element is CheckBox cb && cb.Tag is int)
                    {
                        cb.IsChecked = selectAll;
                    }
                }
            }
        }
        UpdateDeleteSelectedButton();
    }

    private void UpdateDeleteSelectedButton()
    {
        int count = _selectedOrderIds.Count;
        if (count > 0)
        {
            DeleteSelectedBtn.Visibility = Visibility.Visible;
            DeleteSelectedText.Text = $"Delete Selected ({count})";
        }
        else
        {
            DeleteSelectedBtn.Visibility = Visibility.Collapsed;
        }
    }

    private async void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedOrderIds.Count == 0) return;

        int count = _selectedOrderIds.Count;
        if (MessageBox.Show($"Delete {count} selected order(s)? This cannot be undone.", "Confirm Delete",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;

        try
        {
            foreach (var id in _selectedOrderIds.ToList())
            {
                await App.OrderService!.DeleteOrderAsync(id);
            }
            LoadOrderHistory();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error: {RestaurantManager.Services.ExceptionHelper.FormatDetailedMessage(ex)}", "Delete Error", MessageBoxButton.OK, MessageBoxImage.Error);
            LoadOrderHistory();
        }
    }

    // ─── PAYMENT ───

    private void ClosePayment_Click(object sender, RoutedEventArgs e)
    {
        PaymentOverlay.Visibility = Visibility.Collapsed;
    }

    private void PaymentMethod_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not Border border || border.Tag is not string method) return;

        _selectedPaymentMethod = method;
        ResetPaymentMethodHighlights();

        border.BorderBrush = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
        border.Background = new SolidColorBrush(Color.FromRgb(0xff, 0xf7, 0xed));

        bool isSplit = method == "cash_transfer" || method == "cash_pos";
        bool isCashOnly = method == "cash";

        // Show/hide panels
        CashAmountPanel.Visibility = isCashOnly ? Visibility.Visible : Visibility.Collapsed;
        SplitAmountPanel.Visibility = isSplit ? Visibility.Visible : Visibility.Collapsed;
        ChangePanel.Visibility = Visibility.Collapsed;
        SplitBalancePanel.Visibility = Visibility.Collapsed;

        if (isSplit)
        {
            SplitSecondLabel.Text = method == "cash_transfer" ? "TRANSFER AMOUNT" : "POS AMOUNT";
            SplitCashBox.Text = "";
            SplitSecondBox.Text = "";
            ConfirmPaymentBtn.IsEnabled = false;
            SplitCashBox.Focus();
        }
        else if (isCashOnly)
        {
            AmountReceivedBox.Text = "";
            ConfirmPaymentBtn.IsEnabled = false;
            AmountReceivedBox.Focus();
        }
        else
        {
            // POS, Transfer — confirm immediately
            ConfirmPaymentBtn.IsEnabled = true;
        }
    }

    private void SplitAmount_Changed(object sender, TextChangedEventArgs e)
    {
        decimal cashAmt = 0, secondAmt = 0;
        decimal.TryParse(SplitCashBox.Text.Trim(), out cashAmt);
        decimal.TryParse(SplitSecondBox.Text.Trim(), out secondAmt);

        var total = _paymentTotal;
        var sum = cashAmt + secondAmt;

        if (sum >= total && cashAmt > 0 && secondAmt > 0)
        {
            var overpay = sum - total;
            if (overpay > 0)
            {
                SplitBalanceLabel.Text = "Change";
                SplitBalanceText.Text = Fmt(overpay);
            }
            else
            {
                SplitBalanceLabel.Text = "Balanced ✓";
                SplitBalanceText.Text = Fmt(0);
            }
            SplitBalancePanel.Visibility = Visibility.Visible;
            ConfirmPaymentBtn.IsEnabled = true;
        }
        else
        {
            var remaining = total - sum;
            SplitBalanceLabel.Text = "Remaining";
            SplitBalanceText.Text = Fmt(remaining > 0 ? remaining : 0);
            SplitBalancePanel.Visibility = (cashAmt > 0 || secondAmt > 0) ? Visibility.Visible : Visibility.Collapsed;
            ConfirmPaymentBtn.IsEnabled = false;
        }
    }

    private void ResetPaymentMethodHighlights()
    {
        var defaultBrush = new SolidColorBrush(Color.FromRgb(0xe4, 0xe4, 0xe7));
        var whiteBrush = Brushes.White;
        foreach (var b in new[] { PayCash, PayTransfer, PayPOS, PayCashTransfer, PayCashPOS })
        {
            b.BorderBrush = defaultBrush;
            b.Background = whiteBrush;
        }
    }

    private void AmountReceived_Changed(object sender, TextChangedEventArgs e)
    {
        if (!decimal.TryParse(AmountReceivedBox.Text.Trim(), out var received))
        {
            ChangePanel.Visibility = Visibility.Collapsed;
            ConfirmPaymentBtn.IsEnabled = false;
            return;
        }

        var total = _paymentTotal;
        if (received >= total)
        {
            var change = received - total;
            ChangeText.Text = Fmt(change);
            ChangePanel.Visibility = Visibility.Visible;
            ConfirmPaymentBtn.IsEnabled = true;
        }
        else
        {
            ChangePanel.Visibility = Visibility.Collapsed;
            ConfirmPaymentBtn.IsEnabled = false;
        }
    }

    private async void ConfirmPayment_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Order savedOrder;

            if (_paymentFromHistory)
            {
                // Payment from order history detail
                if (_detailOrder == null) return;
                _detailOrder.Status = "completed";
                _detailOrder.PaymentMethod = _selectedPaymentMethod;
                savedOrder = await App.OrderService!.UpdateOrderAsync(_detailOrder);

                // Build items list from the order's existing items
                var historyItems = _detailOrder.Items.Select(oi => new OrderItemEntry
                {
                    InventoryItemId = oi.InventoryItemId ?? 0,
                    Name = oi.InventoryItem?.Name ?? "Item",
                    Price = oi.Price,
                    Quantity = oi.Quantity
                }).ToList();

                PaymentOverlay.Visibility = Visibility.Collapsed;
                PrintReceipt(savedOrder, historyItems, _selectedPaymentMethod);
                _detailOrder = null;
                LoadOrderHistory();
            }
            else
            {
                // Payment from new order tab
                var items = CurrentItems;
                if (items.Count == 0) return;

                int? tableId = null;
                if (int.TryParse(OrderTableNumber.Text.Trim(), out var tid)) tableId = tid;

                int tabToClose = _activeTabIndex;

                if (CurrentEditingOrderId.HasValue)
                {
                    var order = await App.OrderService!.GetOrderAsync(CurrentEditingOrderId.Value);
                    if (order == null) return;

                    order.TableId = tableId;
                    order.TableNumber = OrderTableNumber.Text.Trim();
                    order.WaiterId = (int?)OrderWaiterComboBox.SelectedValue;
                    order.WaiterName = (OrderWaiterComboBox.SelectedItem as Waiter)?.Name ?? "";
                    order.Notes = OrderNotes.Text.Trim();
                    order.Status = "completed";
                    order.PaymentMethod = _selectedPaymentMethod;
                    order.Total = items.Sum(i => i.Total);
                    order.Items.Clear();
                    foreach (var entry in items)
                    {
                        order.Items.Add(new OrderItem
                        {
                            InventoryItemId = entry.InventoryItemId,
                            Quantity = entry.Quantity,
                            Price = entry.Price,
                            ImagePath = entry.ImagePath ?? GetItemImagePath(entry.InventoryItemId)
                        });
                    }
                    savedOrder = await App.OrderService.UpdateOrderAsync(order);
                }
                else
                {
                    var orderNumber = GenerateOrderNumber();
                    var order = new Order
                    {
                        OrderNumber = orderNumber,
                        TableId = tableId,
                        TableNumber = OrderTableNumber.Text.Trim(),
                        UserId = App.CurrentUser?.Id,
                        WaiterId = (int?)OrderWaiterComboBox.SelectedValue,
                        WaiterName = (OrderWaiterComboBox.SelectedItem as Waiter)?.Name ?? "",
                        Status = "completed",
                        PaymentMethod = _selectedPaymentMethod,
                        Notes = OrderNotes.Text.Trim(),
                        Total = items.Sum(i => i.Total)
                    };
                    foreach (var entry in items)
                    {
                        order.Items.Add(new OrderItem
                        {
                            InventoryItemId = entry.InventoryItemId,
                            Quantity = entry.Quantity,
                            Price = entry.Price,
                            ImagePath = entry.ImagePath ?? GetItemImagePath(entry.InventoryItemId)
                        });
                    }
                    savedOrder = await App.OrderService!.CreateOrderAsync(order);
                }

                PaymentOverlay.Visibility = Visibility.Collapsed;
                PrintReceipt(savedOrder, items, _selectedPaymentMethod);
                ClosePaidTab(tabToClose);
                LoadMenuItems();
            }
        }
        catch (Exception ex)
        {
            var msg = ex.InnerException?.Message ?? ex.Message;
            MessageBox.Show($"Error: {msg}", "Payment Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public static FlowDocument BuildReceiptDocument(Order order, List<OrderItemEntry> items, string paymentMethod, BrandingSettings settings, string operatorName, decimal? amountReceived = null, decimal? splitCash = null, decimal? splitSecond = null)
    {
        var payLabel = paymentMethod switch
        {
            "cash" => "Cash",
            "transfer" => "Bank Transfer",
            "pos" => "POS",
            "cash_transfer" => "Cash & Transfer",
            "cash_pos" => "Cash & POS",
            _ => paymentMethod
        };

        const int W = 42; // receipt width in characters
        var doc = new System.Windows.Documents.FlowDocument();
        doc.FontFamily = new FontFamily("Consolas");
        doc.FontSize = 12;
        doc.PagePadding = new Thickness(20, 15, 20, 15);
        doc.ColumnWidth = double.PositiveInfinity;

        void AddText(string text, bool bold = false, TextAlignment align = TextAlignment.Left)
        {
            var paddedText = text.Length < W ? text + new string(' ', W - text.Length) : text;
            var run = new System.Windows.Documents.Run(paddedText);
            if (bold) run.FontWeight = FontWeights.Bold;
            var para = new System.Windows.Documents.Paragraph(run)
            {
                TextAlignment = align,
                Margin = new Thickness(0, 0, 0, 0)
            };
            doc.Blocks.Add(para);
        }

        List<string> WrapText(string text, int width)
        {
            var res = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return new List<string> { "" };
            var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var currentLine = "";
            foreach (var word in words)
            {
                if ((currentLine + " " + word).Trim().Length <= width)
                    currentLine = (currentLine + " " + word).Trim();
                else
                {
                    if (!string.IsNullOrEmpty(currentLine)) res.Add(currentLine);
                    var remaining = word;
                    while (remaining.Length > width)
                    {
                        res.Add(remaining.Substring(0, width));
                        remaining = remaining.Substring(width);
                    }
                    currentLine = remaining;
                }
            }
            if (!string.IsNullOrEmpty(currentLine)) res.Add(currentLine);
            return res;
        }

        void AddSep(bool thick = false)
        {
            AddText(new string(thick ? '-' : '-', W), false, TextAlignment.Left);
        }

        string Center(string text)
        {
            if (text.Length >= W) return text;
            int pad = (W - text.Length) / 2;
            return new string(' ', pad) + text;
        }

        string FmtVal(decimal amt) => settings.FormatCurrency(amt);

        // === LOGO ===
        var resolvedLogoPath = AdminSettingsView.ResolveImagePath(settings.LogoImagePath);
        if (settings.PrintLogoOnReceipt && resolvedLogoPath != null)
        {
            try
            {
                var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(resolvedLogoPath, UriKind.Absolute);
                bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                var img = new System.Windows.Controls.Image
                {
                    Source = bitmap,
                    Width = 50,
                    Height = 50,
                    Stretch = Stretch.Uniform
                };
                var inlineContainer = new System.Windows.Documents.InlineUIContainer(img);
                var para = new System.Windows.Documents.Paragraph(inlineContainer)
                {
                    TextAlignment = TextAlignment.Left,
                    Margin = new Thickness(120, 4, 0, 4)
                };
                doc.Blocks.Add(para);
            }
            catch (Exception ex) { App.Logger?.LogWarning(ex, "Failed to load logo for receipt"); }
        }

        // === HEADER ===
        AddSep(true);
        AddText(Center(settings.BusinessNameLine1), true);
        if (!string.IsNullOrWhiteSpace(settings.BusinessNameLine2))
            AddText(Center(settings.BusinessNameLine2));

        if (!string.IsNullOrWhiteSpace(settings.ReceiptHeader))
        {
            foreach (var line in settings.ReceiptHeader.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                AddText(Center(line.Trim()));
        }
        AddSep(true);

        // === ORDER INFO (Centralized Operator + Roaming Waiter model) ===
        AddText("");
        AddText($"Order #:   {order.OrderNumber}", true);
        AddText($"Date:      {order.CreatedAt:dd MMM yyyy  hh:mm tt}");
        if (!string.IsNullOrWhiteSpace(order.TableNumber))
            AddText($"Table:     {order.TableNumber}");
        else if (order.TableId.HasValue)
            AddText($"Table:     #{order.TableId}");
        if (!string.IsNullOrWhiteSpace(order.WaiterName))
            AddText($"Waiter:    {order.WaiterName}");
        AddText($"Operator:  {operatorName}");
        AddText("");
        AddSep();

        // === ITEMS (2-line layout: Order name at top, qty x price = amount in row below) ===
        AddSep();

        foreach (var item in items)
        {
            // Row 1: Item / Order Name at top
            var nameLines = WrapText(item.Name, W);
            foreach (var nl in nameLines)
            {
                AddText(nl, true);
            }

            // Row 2: 1 x qty = amount in that row
            var leftCol = $"    {item.Quantity} x {item.Price:N2}";
            var rightCol = $"{item.Total:N2}";
            int padSpaces = Math.Max(1, (W - 1) - leftCol.Length - rightCol.Length);
            AddText($"{leftCol}{new string(' ', padSpaces)}{rightCol}", false);
        }
        AddText("");

        AddSep();

        // === TOTALS ===
        if (order.Discount > 0)
        {
            var subLabel = " SUBTOTAL";
            var subVal = FmtVal(order.Subtotal);
            int subSpaces = Math.Max(1, (W - 1) - subLabel.Length - subVal.Length);
            AddText($"{subLabel}{new string(' ', subSpaces)}{subVal}");

            var discLabel = " DISCOUNT";
            var discVal = $"-{FmtVal(order.Discount)}";
            int discSpaces = Math.Max(1, (W - 1) - discLabel.Length - discVal.Length);
            AddText($"{discLabel}{new string(' ', discSpaces)}{discVal}");
        }

        var totalLabel = " TOTAL";
        var totalVal = FmtVal(order.Total);
        int totalSpaces = Math.Max(1, (W - 1) - totalLabel.Length - totalVal.Length);
        AddText($"{totalLabel}{new string(' ', totalSpaces)}{totalVal}", true);
        AddText("");

        AddText($" Payment:  {payLabel}");

        if (paymentMethod == "cash" && amountReceived.HasValue)
        {
            var recLabel = " Received:";
            var recVal = FmtVal(amountReceived.Value);
            int recSpaces = Math.Max(1, (W - 1) - recLabel.Length - recVal.Length);
            AddText($"{recLabel}{new string(' ', recSpaces)}{recVal}");

            var chgLabel = " Change:";
            var chgVal = FmtVal(amountReceived.Value - order.Total);
            int chgSpaces = Math.Max(1, (W - 1) - chgLabel.Length - chgVal.Length);
            AddText($"{chgLabel}{new string(' ', chgSpaces)}{chgVal}");
        }
        else if ((paymentMethod == "cash_transfer" || paymentMethod == "cash_pos") && splitCash.HasValue && splitSecond.HasValue)
        {
            var secondLabel = paymentMethod == "cash_transfer" ? "Transfer:" : "POS:";
            var cLabel = " Cash:";
            var cVal = FmtVal(splitCash.Value);
            int cSpaces = Math.Max(1, (W - 1) - cLabel.Length - cVal.Length);
            AddText($"{cLabel}{new string(' ', cSpaces)}{cVal}");

            var sLabel = $" {secondLabel}";
            var sVal = FmtVal(splitSecond.Value);
            int sSpaces = Math.Max(1, (W - 1) - sLabel.Length - sVal.Length);
            AddText($"{sLabel}{new string(' ', sSpaces)}{sVal}");

            var overpay = splitCash.Value + splitSecond.Value - order.Total;
            if (overpay > 0)
            {
                var chgLabel = " Change:";
                var chgVal = FmtVal(overpay);
                int chgSpaces = Math.Max(1, (W - 1) - chgLabel.Length - chgVal.Length);
                AddText($"{chgLabel}{new string(' ', chgSpaces)}{chgVal}");
            }
        }

        AddSep(true);

        // === FOOTER ===
        if (!string.IsNullOrWhiteSpace(settings.ReceiptFooter))
        {
            foreach (var line in settings.ReceiptFooter.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = line.Trim();
                if (trimmed.Contains("imax Digital Fusion") || trimmed.Contains("2348033697365")) continue; // Dedup
                if (trimmed.Length > W)
                {
                    foreach (var wl in WrapText(trimmed, W)) AddText(Center(wl));
                }
                else
                {
                    AddText(Center(trimmed));
                }
            }
        }
        else
        {
            AddText(Center("Thank you for your patronage!"));
            AddText(Center("Please visit us again."));
        }
        AddSep();
        AddText(Center("Built by imax Digital Fusion"));
        AddText(Center("2348033697365"));
        AddSep(true);

        return doc;
    }

    private void PrintReceipt(Order order, List<OrderItemEntry> items, string paymentMethod)
    {
        decimal? amountReceived = (paymentMethod == "cash" && decimal.TryParse(AmountReceivedBox.Text.Trim(), out var rec)) ? rec : null;
        decimal? splitCash = (decimal.TryParse(SplitCashBox.Text.Trim(), out var sc)) ? sc : null;
        decimal? splitSecond = (decimal.TryParse(SplitSecondBox.Text.Trim(), out var ss)) ? ss : null;

        var doc = BuildReceiptDocument(order, items, paymentMethod, _settings, order.User?.Name ?? App.CurrentUser?.Name ?? "Cashier", amountReceived, splitCash, splitSecond);

        // Intelligent Printer Selection
        try
        {
            var printDialog = new PrintDialog();
            bool shouldShowDialog = false;

            // 1. Get default printer name
            var defaultQueue = LocalPrintServer.GetDefaultPrintQueue();
            string printerName = defaultQueue.Name.ToLower();

            // 2. Decide if we should show the dialog or print directly
            if (printerName.Contains("pdf") || 
                printerName.Contains("xps") || 
                printerName.Contains("onenote") || 
                printerName.Contains("anydesk") || 
                printerName.Contains("fax"))
            {
                shouldShowDialog = true;
            }

            if (shouldShowDialog)
            {
                var preview = new ReceiptPreviewWindow(doc, order.OrderNumber);
                preview.Owner = Window.GetWindow(this);
                preview.ShowDialog();
                return;
            }

            // Clone for printing and set page size
            var printDoc = doc; 
            printDoc.ColumnWidth = double.PositiveInfinity;
            printDoc.TextAlignment = TextAlignment.Left;

            var pageWidth = printDialog.PrintableAreaWidth;
            var pageHeight = printDialog.PrintableAreaHeight;

            // Detect receipt/thermal printers
            if (pageWidth < 350)
            {
                printDoc.PagePadding = new Thickness(4, 2, 4, 2);
                printDoc.FontSize = pageWidth < 250 ? 8 : 9;
            }
            else
            {
                printDoc.PagePadding = new Thickness(20, 15, 20, 15);
            }

            var paginator = ((IDocumentPaginatorSource)printDoc).DocumentPaginator;
            paginator.PageSize = new Size(pageWidth, pageHeight);
            
            printDialog.PrintDocument(paginator, $"Receipt_{order.OrderNumber}");
        }
        catch (Exception ex)
        {
            App.Logger?.LogError(ex, "Direct print failed, showing preview window");
            try
            {
                var preview = new ReceiptPreviewWindow(doc, order.OrderNumber);
                preview.Owner = Window.GetWindow(this);
                preview.ShowDialog();
            }
            catch
            {
                MessageBox.Show($"Direct print failed: {ex.Message}", "Print Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}