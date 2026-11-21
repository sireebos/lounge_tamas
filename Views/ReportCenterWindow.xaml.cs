using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using RestaurantManager.Models;

namespace RestaurantManager.Views;

public partial class ReportCenterWindow : Window
{
    private const int RW = 42;

    private string _activeTab = "endofday";
    private string _activeFilter = "today";
    private string _activeShift = "all";
    private DateTime _filterFrom;
    private DateTime _filterTo;

    private List<Order> _allOrders = new();
    private List<User> _allUsers = new();
    private List<Waiter> _allWaiters = new();
    private List<InventoryItem> _allItems = new();
    private List<(string Key, string Label)> _itemList = new();
    private BrandingSettings _settings = new();

    public ReportCenterWindow()
    {
        InitializeComponent();
        _filterFrom = DateTime.Now.Date;
        _filterTo = DateTime.Now.Date;
        DateFromPicker.SelectedDate = _filterFrom;
        DateToPicker.SelectedDate = _filterTo;
        HighlightDateBtn("today");
        UpdatePeriodLabel();
        Loaded += async (_, _) => await LoadDataAsync();
        SetActiveTab("endofday");
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            try { DragMove(); } catch { }
        }
    }

    private async Task LoadDataAsync()
    {
        try
        {
            _settings = await App.BrandingService!.GetSettingsAsync();
            _allUsers = await App.UserService!.GetAllUsersAsync();
            _allWaiters = await App.WaiterService!.GetAllWaitersAsync();
            _allOrders = await App.OrderService!.GetAllOrdersAsync();
            _allItems = await App.InventoryService!.GetAllItemsAsync();

            // Populate Waiter combos
            PopulateWaiterCombos();

            // Populate Cashier combos
            PopulateCashierCombos();

            // Populate item list
            _itemList = _allItems.OrderBy(i => i.Name).Select(i => (Key: i.Id.ToString(), Label: i.Name)).ToList();
            PopulateItemList("");

            // Refresh KPIs for active view
            RefreshAllKpis();
        }
        catch (Exception ex)
        {
            App.Logger?.LogWarning(ex, "Failed to load report data");
        }
    }

    private void PopulateWaiterCombos()
    {
        // For By Waiter tab
        WaiterCombo.Items.Clear();
        WaiterCombo.Items.Add(new ComboBoxItem { Content = "📋 All Waiters (Summary)", Tag = "__all__" });
        foreach (var w in _allWaiters.OrderBy(w => w.Name))
        {
            var code = string.IsNullOrWhiteSpace(w.Code) ? "" : $" [{w.Code}]";
            WaiterCombo.Items.Add(new ComboBoxItem { Content = $"{w.Name}{code}", Tag = w.Id.ToString() });
        }
        WaiterCombo.SelectedIndex = 0;

        // For EOD tab sub-filter
        EodWaiterCombo.Items.Clear();
        EodWaiterCombo.Items.Add(new ComboBoxItem { Content = "📋 All Roaming Waiters", Tag = "__all__" });
        foreach (var w in _allWaiters.OrderBy(w => w.Name))
            EodWaiterCombo.Items.Add(new ComboBoxItem { Content = w.Name, Tag = w.Id.ToString() });
        EodWaiterCombo.SelectedIndex = 0;

        // For Cashier tab cross-filter
        CashierWaiterCrossCombo.Items.Clear();
        CashierWaiterCrossCombo.Items.Add(new ComboBoxItem { Content = "🌐 All Waiters", Tag = "__all__" });
        foreach (var w in _allWaiters.OrderBy(w => w.Name))
            CashierWaiterCrossCombo.Items.Add(new ComboBoxItem { Content = w.Name, Tag = w.Id.ToString() });
        CashierWaiterCrossCombo.SelectedIndex = 0;
    }

    private void PopulateCashierCombos()
    {
        // For By Cashier tab
        CashierCombo.Items.Clear();
        CashierCombo.Items.Add(new ComboBoxItem { Content = "📋 All Cashiers / Operators", Tag = "__all__" });
        foreach (var u in _allUsers.OrderBy(u => u.Name))
            CashierCombo.Items.Add(new ComboBoxItem { Content = $"{u.Name} ({u.Role})", Tag = u.Id.ToString() });
        CashierCombo.SelectedIndex = 0;

        // For EOD tab sub-filter
        EodCashierCombo.Items.Clear();
        EodCashierCombo.Items.Add(new ComboBoxItem { Content = "📋 All Cashiers / Operators", Tag = "__all__" });
        foreach (var u in _allUsers.OrderBy(u => u.Name))
            EodCashierCombo.Items.Add(new ComboBoxItem { Content = u.Name, Tag = u.Id.ToString() });
        EodCashierCombo.SelectedIndex = 0;

        // For Waiter tab cross-filter
        WaiterCashierCrossCombo.Items.Clear();
        WaiterCashierCrossCombo.Items.Add(new ComboBoxItem { Content = "🌐 All Operators", Tag = "__all__" });
        foreach (var u in _allUsers.OrderBy(u => u.Name))
            WaiterCashierCrossCombo.Items.Add(new ComboBoxItem { Content = u.Name, Tag = u.Id.ToString() });
        WaiterCashierCrossCombo.SelectedIndex = 0;
    }

    // ─── TAB SWITCHING ───

    private void SetActiveTab(string tab)
    {
        _activeTab = tab;
        var activeBg = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
        var activeFg = Brushes.White;
        var normalBg = Brushes.Transparent;
        var normalFg = new SolidColorBrush(Color.FromRgb(0x71, 0x71, 0x7a));
        var activeBorder = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
        var normalBorder = Brushes.Transparent;

        foreach (var b in new[] { TabEndOfDay, TabByWaiter, TabByCashier, TabByItem })
        {
            if (b == null) continue;
            bool active = (b == TabEndOfDay && tab == "endofday") ||
                          (b == TabByWaiter && tab == "bywaiter") ||
                          (b == TabByCashier && tab == "bycashier") ||
                          (b == TabByItem && tab == "byitem");
            b.Background = normalBg;
            b.Foreground = active ? activeBg : normalFg;
            b.BorderBrush = active ? activeBorder : normalBorder;
        }

        // Show/hide sections
        if (EndOfDaySection != null) EndOfDaySection.Visibility = tab == "endofday" ? Visibility.Visible : Visibility.Collapsed;
        if (WaiterSection != null) WaiterSection.Visibility = tab == "bywaiter" ? Visibility.Visible : Visibility.Collapsed;
        if (CashierSection != null) CashierSection.Visibility = tab == "bycashier" ? Visibility.Visible : Visibility.Collapsed;
        if (ItemSection != null) ItemSection.Visibility = tab == "byitem" ? Visibility.Visible : Visibility.Collapsed;

        if (PrintBtnText != null)
        {
            PrintBtnText.Text = tab switch
            {
                "endofday" => "Print End of Day Report",
                "bywaiter" => "Print Waiter Settlement Slip",
                "bycashier" => "Print Cashier Balancing Slip",
                "byitem" => "Print Product Sales Report",
                _ => "Print Report"
            };
        }

        RefreshAllKpis();
    }

    private void TabEndOfDay_Click(object s, RoutedEventArgs e) => SetActiveTab("endofday");
    private void TabByWaiter_Click(object s, RoutedEventArgs e) => SetActiveTab("bywaiter");
    private void TabByCashier_Click(object s, RoutedEventArgs e) => SetActiveTab("bycashier");
    private void TabByItem_Click(object s, RoutedEventArgs e) => SetActiveTab("byitem");

    // ─── DATE & SHIFT FILTERS ───

    private void DateFilter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string filter) return;
        _activeFilter = filter;
        var today = DateTime.Now.Date;
        switch (filter)
        {
            case "yesterday": _filterFrom = today.AddDays(-1); _filterTo = today.AddDays(-1); break;
            case "today": _filterFrom = today; _filterTo = today; break;
            case "week": _filterFrom = today.AddDays(-(int)today.DayOfWeek); _filterTo = today; break;
            case "month": _filterFrom = new DateTime(today.Year, today.Month, 1); _filterTo = today; break;
            case "custom": break;
        }
        CustomDatePanel.Visibility = filter == "custom" ? Visibility.Visible : Visibility.Collapsed;
        if (filter != "custom")
        {
            DateFromPicker.SelectedDate = _filterFrom;
            DateToPicker.SelectedDate = _filterTo;
        }
        HighlightDateBtn(filter);
        UpdatePeriodLabel();
        RefreshAllKpis();
    }

    private void CustomDate_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (DateFromPicker.SelectedDate.HasValue) _filterFrom = DateFromPicker.SelectedDate.Value;
        if (DateToPicker.SelectedDate.HasValue) _filterTo = DateToPicker.SelectedDate.Value;
        _activeFilter = "custom";
        HighlightDateBtn("custom");
        UpdatePeriodLabel();
        RefreshAllKpis();
    }

    private void HighlightDateBtn(string active)
    {
        var activeBg = new SolidColorBrush(Color.FromRgb(0xff, 0x57, 0x22));
        var activeFg = Brushes.White;
        var normalBg = Brushes.White;
        var normalFg = new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8b));

        foreach (var btn in new[] { BtnYesterday, BtnToday, BtnWeek, BtnMonth, BtnCustom })
        {
            if (btn == null) continue;
            bool isActive = btn.Tag?.ToString() == active;
            btn.Background = isActive ? activeBg : normalBg;
            btn.Foreground = isActive ? activeFg : normalFg;
        }
    }

    private void UpdatePeriodLabel()
    {
        if (PeriodLabel == null) return;
        PeriodLabel.Text = _activeFilter switch
        {
            "yesterday" => $"Yesterday — {_filterFrom:MMM dd, yyyy}",
            "today" => $"Today — {_filterFrom:MMM dd, yyyy}",
            "week" => $"This Week — {_filterFrom:MMM dd} to {_filterTo:MMM dd, yyyy}",
            "month" => $"This Month — {_filterFrom:MMMM yyyy}",
            _ => $"{_filterFrom:MMM dd, yyyy} — {_filterTo:MMM dd, yyyy}"
        };
    }

    private void ShiftCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ShiftCombo?.SelectedItem is ComboBoxItem item)
        {
            _activeShift = item.Tag?.ToString() ?? "all";
            if (ShiftSummaryBadge != null)
            {
                ShiftSummaryBadge.Text = _activeShift switch
                {
                    "morning" => "Morning Shift (06:00 - 16:00)",
                    "evening" => "Evening / Lounge Shift (16:00 - 06:00)",
                    _ => "Full Day (All Shifts)"
                };
            }
            RefreshAllKpis();
        }
    }

    // ─── SCOPE & SELECTION EVENTS ───

    private void EodScopeCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (EodScopeCombo?.SelectedItem is ComboBoxItem item)
        {
            var tag = item.Tag?.ToString();
            if (EodWaiterSubPanel != null) EodWaiterSubPanel.Visibility = tag == "waiter" ? Visibility.Visible : Visibility.Collapsed;
            if (EodCashierSubPanel != null) EodCashierSubPanel.Visibility = tag == "cashier" ? Visibility.Visible : Visibility.Collapsed;
            RefreshAllKpis();
        }
    }

    private void EodFilter_Changed(object sender, SelectionChangedEventArgs e) => RefreshAllKpis();
    private void WaiterCombo_Changed(object sender, SelectionChangedEventArgs e) => RefreshAllKpis();
    private void CashierCombo_Changed(object sender, SelectionChangedEventArgs e) => RefreshAllKpis();

    // ─── FILTER ORDER QUERY ───

    private List<Order> GetFilteredOrders(string? forceShift = null)
    {
        var shift = forceShift ?? _activeShift;
        var orders = _allOrders
            .Where(o => o.Status == "completed" && o.CreatedAt.Date >= _filterFrom && o.CreatedAt.Date <= _filterTo)
            .ToList();

        if (shift == "morning")
        {
            orders = orders.Where(o => o.CreatedAt.Hour >= 6 && o.CreatedAt.Hour < 16).ToList();
        }
        else if (shift == "evening")
        {
            orders = orders.Where(o => o.CreatedAt.Hour >= 16 || o.CreatedAt.Hour < 6).ToList();
        }

        return orders;
    }

    // ─── LIVE KPI CALCULATION ───

    private void RefreshAllKpis()
    {
        if (!IsLoaded) return;
        var baseOrders = GetFilteredOrders();

        // 1. EOD KPIs
        var eodOrders = baseOrders;
        if (EodScopeCombo?.SelectedItem is ComboBoxItem scopeItem)
        {
            var scope = scopeItem.Tag?.ToString();
            if (scope == "waiter" && EodWaiterCombo?.SelectedItem is ComboBoxItem wi && int.TryParse(wi.Tag?.ToString(), out var wid))
            {
                eodOrders = eodOrders.Where(o => o.WaiterId == wid).ToList();
            }
            else if (scope == "cashier" && EodCashierCombo?.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out var cid))
            {
                eodOrders = eodOrders.Where(o => o.UserId == cid).ToList();
            }
        }
        if (EodKpiRevenue != null) EodKpiRevenue.Text = Fmt(eodOrders.Sum(o => o.Total));
        if (EodKpiOrders != null) EodKpiOrders.Text = $"{eodOrders.Count} orders";
        if (EodKpiCash != null) EodKpiCash.Text = Fmt(CalculateCash(eodOrders));
        if (EodKpiPos != null) EodKpiPos.Text = Fmt(CalculatePos(eodOrders));
        if (EodKpiTransfer != null) EodKpiTransfer.Text = Fmt(CalculateTransfer(eodOrders));

        // 2. Waiter KPIs
        var waiterOrders = baseOrders;
        if (WaiterCombo?.SelectedItem is ComboBoxItem wSel && int.TryParse(wSel.Tag?.ToString(), out var targetWid))
        {
            waiterOrders = waiterOrders.Where(o => o.WaiterId == targetWid).ToList();
        }
        if (WaiterCashierCrossCombo?.SelectedItem is ComboBoxItem wCross && int.TryParse(wCross.Tag?.ToString(), out var crossCid))
        {
            waiterOrders = waiterOrders.Where(o => o.UserId == crossCid).ToList();
        }
        if (WaiterKpiRevenue != null) WaiterKpiRevenue.Text = Fmt(waiterOrders.Sum(o => o.Total));
        if (WaiterKpiOrders != null) WaiterKpiOrders.Text = $"{waiterOrders.Count} slips";
        if (WaiterKpiCash != null) WaiterKpiCash.Text = Fmt(CalculateCash(waiterOrders));
        if (WaiterKpiPos != null) WaiterKpiPos.Text = Fmt(CalculatePos(waiterOrders));
        if (WaiterKpiTransfer != null) WaiterKpiTransfer.Text = Fmt(CalculateTransfer(waiterOrders));

        // 3. Cashier KPIs
        var cashierOrders = baseOrders;
        if (CashierCombo?.SelectedItem is ComboBoxItem cSel && int.TryParse(cSel.Tag?.ToString(), out var targetCid))
        {
            cashierOrders = cashierOrders.Where(o => o.UserId == targetCid).ToList();
        }
        if (CashierWaiterCrossCombo?.SelectedItem is ComboBoxItem cCross && int.TryParse(cCross.Tag?.ToString(), out var crossWid))
        {
            cashierOrders = cashierOrders.Where(o => o.WaiterId == crossWid).ToList();
        }
        if (CashierKpiRevenue != null) CashierKpiRevenue.Text = Fmt(cashierOrders.Sum(o => o.Total));
        if (CashierKpiOrders != null) CashierKpiOrders.Text = $"{cashierOrders.Count} orders";
        if (CashierKpiCash != null) CashierKpiCash.Text = Fmt(CalculateCash(cashierOrders));
        if (CashierKpiPos != null) CashierKpiPos.Text = Fmt(CalculatePos(cashierOrders));
        if (CashierKpiTransfer != null) CashierKpiTransfer.Text = Fmt(CalculateTransfer(cashierOrders));
    }

    private decimal CalculateCash(List<Order> orders)
    {
        return orders.Where(o => (o.PaymentMethod ?? "").ToLower() == "cash").Sum(o => o.Total)
             + orders.Where(o => (o.PaymentMethod ?? "").ToLower().StartsWith("cash_")).Sum(o => o.Total / 2);
    }

    private decimal CalculatePos(List<Order> orders)
    {
        return orders.Where(o => (o.PaymentMethod ?? "").ToLower() == "pos" || (o.PaymentMethod ?? "").ToLower() == "card").Sum(o => o.Total)
             + orders.Where(o => (o.PaymentMethod ?? "").ToLower() == "cash_pos").Sum(o => o.Total / 2);
    }

    private decimal CalculateTransfer(List<Order> orders)
    {
        return orders.Where(o => (o.PaymentMethod ?? "").ToLower() == "transfer").Sum(o => o.Total)
             + orders.Where(o => (o.PaymentMethod ?? "").ToLower() == "cash_transfer").Sum(o => o.Total / 2);
    }

    // ─── ITEM LIST ───

    private void PopulateItemList(string search)
    {
        if (ItemList == null) return;
        ItemList.Items.Clear();
        ItemList.Items.Add(new ListBoxItem { Content = "📋 All Items", Tag = "__all__", FontWeight = FontWeights.SemiBold });

        var filtered = string.IsNullOrWhiteSpace(search)
            ? _itemList
            : _itemList.Where(i => i.Label.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();

        foreach (var (key, label) in filtered)
            ItemList.Items.Add(new ListBoxItem { Content = label, Tag = key });

        if (ItemList.Items.Count > 0)
            ItemList.SelectedIndex = 0;
    }

    private void ItemSearch_Changed(object sender, TextChangedEventArgs e) => PopulateItemList(ItemSearchBox.Text.Trim());
    private void ItemSortCombo_Changed(object sender, SelectionChangedEventArgs e) { }
    private void ItemList_Changed(object sender, SelectionChangedEventArgs e) { }

    // ─── RECEIPT HELPERS ───

    private string Fmt(decimal amount) => _settings.FormatCurrency(amount);

    private FlowDocument CreateReceiptDoc()
    {
        var doc = new FlowDocument();
        doc.FontFamily = new FontFamily("Consolas");
        doc.FontSize = 12;
        doc.PagePadding = new Thickness(20, 15, 20, 15);
        doc.ColumnWidth = double.PositiveInfinity;
        doc.TextAlignment = TextAlignment.Left;
        return doc;
    }

    private void AddRLine(FlowDocument doc, string text, bool bold = false)
    {
        var paddedText = text.Length < RW ? text + new string(' ', RW - text.Length) : text;
        var para = new Paragraph(new Run(paddedText))
        { Margin = new Thickness(0), TextAlignment = TextAlignment.Left };
        if (bold) para.FontWeight = FontWeights.Bold;
        doc.Blocks.Add(para);
    }

    private string CT(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length >= RW) return text;
        int pad = (RW - text.Length) / 2;
        return new string(' ', pad) + text;
    }

    private void AddRSep(FlowDocument doc, bool dbl = false)
    {
        AddRLine(doc, new string(dbl ? '═' : '─', RW));
    }

    private List<string> WrapText(string text, int width)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text)) return new List<string> { "" };

        var words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var currentLine = "";

        foreach (var word in words)
        {
            if ((currentLine + " " + word).Trim().Length <= width)
            {
                currentLine = (currentLine + " " + word).Trim();
            }
            else
            {
                if (!string.IsNullOrEmpty(currentLine)) result.Add(currentLine);
                var remainingWord = word;
                while (remainingWord.Length > width)
                {
                    result.Add(remainingWord.Substring(0, width));
                    remainingWord = remainingWord.Substring(width);
                }
                currentLine = remainingWord;
            }
        }
        if (!string.IsNullOrEmpty(currentLine)) result.Add(currentLine);
        return result;
    }

    private void AddRRow(FlowDocument doc, string name, int nameWidth, string otherCols, bool bold = false)
    {
        var lines = WrapText(name, nameWidth);
        for (int i = 0; i < lines.Count - 1; i++)
        {
            AddRLine(doc, " " + lines[i], bold);
        }
        AddRLine(doc, $" {lines.Last().PadRight(nameWidth)} {otherCols}", bold);
    }

    // ─── PRINT ROUTER ───

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        var baseOrders = GetFilteredOrders();
        var userLookup = _allUsers.ToDictionary(u => u.Id, u => u.Name);

        switch (_activeTab)
        {
            case "endofday":
                PrintEndOfDay(baseOrders, userLookup);
                break;
            case "bywaiter":
                PrintByWaiter(baseOrders);
                break;
            case "bycashier":
                PrintByCashier(baseOrders, userLookup);
                break;
            case "byitem":
                PrintByItem(baseOrders);
                break;
        }
    }

    // ─── PRINT: 1. FULL END OF DAY REPORT ───

    private void PrintEndOfDay(List<Order> baseOrders, Dictionary<int, string> userLookup)
    {
        var orders = baseOrders;
        string scopeSubtitle = "ALL STAFF & WAITERS";

        if (EodScopeCombo?.SelectedItem is ComboBoxItem scopeItem)
        {
            var scope = scopeItem.Tag?.ToString();
            if (scope == "waiter" && EodWaiterCombo?.SelectedItem is ComboBoxItem wi && int.TryParse(wi.Tag?.ToString(), out var wid))
            {
                orders = orders.Where(o => o.WaiterId == wid).ToList();
                scopeSubtitle = $"WAITER: {wi.Content?.ToString()?.ToUpper()}";
            }
            else if (scope == "cashier" && EodCashierCombo?.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out var cid))
            {
                orders = orders.Where(o => o.UserId == cid).ToList();
                scopeSubtitle = $"CASHIER: {ci.Content?.ToString()?.ToUpper()}";
            }
        }

        var doc = CreateReceiptDoc();
        bool isToday = _filterFrom == _filterTo && _filterFrom == DateTime.Now.Date;
        string shiftText = _activeShift switch { "morning" => "Morning Shift", "evening" => "Evening/Lounge Shift", _ => "All Shifts" };

        AddRLine(doc, CT(_settings?.BusinessNameLine1 ?? "Tama's Palace Lounge"), true);
        if (!string.IsNullOrWhiteSpace(_settings?.BusinessNameLine2))
            AddRLine(doc, CT(_settings.BusinessNameLine2));

        AddRLine(doc, CT(isToday ? "END OF DAY REPORT" : "PERIOD SALES ANALYSIS REPORT"), true);
        AddRLine(doc, CT($"Scope: {scopeSubtitle}"));
        AddRLine(doc, CT($"Period: {_filterFrom:MMM dd, yyyy} - {_filterTo:MMM dd, yyyy}"));
        AddRLine(doc, CT($"Shift: {shiftText} | Printed: {DateTime.Now:MMM dd HH:mm}"));
        AddRLine(doc, CT($"Audited By: {App.CurrentUser?.Name ?? "Admin"}"));
        AddRSep(doc, true);

        // 1. EXECUTIVE SUMMARY
        AddRLine(doc, " EXECUTIVE SALES SUMMARY", true);
        AddRSep(doc);
        AddRLine(doc, $" {"Total Orders",-24} {orders.Count,14}");
        AddRLine(doc, $" {"Total Revenue",-24} {Fmt(orders.Sum(o => o.Total)),14}", true);
        AddRLine(doc, $" {"Average Order Spend",-24} {Fmt(orders.Count > 0 ? orders.Average(o => o.Total) : 0),14}");
        AddRLine(doc, $" {"Total Items Sold",-24} {orders.Sum(o => o.Items.Sum(i => i.Quantity)),14}");
        AddRSep(doc);
        AddRLine(doc, "");

        // 2. PAYMENT METHODS
        AddRLine(doc, " PAYMENT METHODS BREAKDOWN", true);
        AddRSep(doc);
        AddRLine(doc, $" {"Cash Collected",-24} {Fmt(CalculateCash(orders)),14}");
        AddRLine(doc, $" {"POS Card Terminals",-24} {Fmt(CalculatePos(orders)),14}");
        AddRLine(doc, $" {"Bank Transfers",-24} {Fmt(CalculateTransfer(orders)),14}");
        AddRSep(doc);
        AddRLine(doc, $" {"TOTAL SETTLED",-24} {Fmt(orders.Sum(o => o.Total)),14}", true);
        AddRSep(doc);
        AddRLine(doc, "");

        // 3. SALES & REMITTANCE BY ROAMING WAITER
        AddRLine(doc, " SALES & REMITTANCE BY WAITER", true);
        AddRSep(doc);
        AddRLine(doc, $" {"Waiter",-12} {"Orders",6} {"Cash Remit",10} {"Total Rev",10}");
        AddRSep(doc);
        var waiterGroups = orders
            .GroupBy(o => new { o.WaiterId, Name = string.IsNullOrWhiteSpace(o.WaiterName) ? "Unassigned" : o.WaiterName })
            .OrderByDescending(g => g.Sum(o => o.Total));

        foreach (var wg in waiterGroups)
        {
            var wOrders = wg.ToList();
            var wCash = CalculateCash(wOrders);
            var wTotal = wOrders.Sum(o => o.Total);
            var otherCols = $"{wOrders.Count,6} {Fmt(wCash),10} {Fmt(wTotal),10}";
            AddRRow(doc, wg.Key.Name, 12, otherCols);
        }
        AddRSep(doc);
        AddRLine(doc, "");

        // 4. SALES & BALANCING BY CASHIER / OPERATOR
        AddRLine(doc, " SALES & BALANCING BY CASHIER", true);
        AddRSep(doc);
        AddRLine(doc, $" {"Cashier",-12} {"Orders",6} {"Drawer Cash",10} {"Total Rev",10}");
        AddRSep(doc);
        var cashierGroups = orders
            .Where(o => o.UserId.HasValue)
            .GroupBy(o => o.UserId!.Value)
            .OrderByDescending(g => g.Sum(o => o.Total));

        foreach (var cg in cashierGroups)
        {
            var cOrders = cg.ToList();
            var nm = userLookup.TryGetValue(cg.Key, out var n) ? n : $"User #{cg.Key}";
            var cCash = CalculateCash(cOrders);
            var cTotal = cOrders.Sum(o => o.Total);
            var otherCols = $"{cOrders.Count,6} {Fmt(cCash),10} {Fmt(cTotal),10}";
            AddRRow(doc, nm, 12, otherCols);
        }
        AddRSep(doc);
        AddRLine(doc, "");

        // 5. TOP SELLING PRODUCTS
        AddRLine(doc, " TOP SELLING PRODUCTS", true);
        AddRSep(doc);
        var topItems = orders.SelectMany(o => o.Items)
            .GroupBy(i => i.InventoryItem?.Name ?? i.Name ?? "Unknown")
            .Select(g => new { Name = g.Key, Qty = g.Sum(i => i.Quantity), Revenue = g.Sum(i => i.Price * i.Quantity) })
            .OrderByDescending(g => g.Revenue).Take(10).ToList();

        foreach (var it in topItems)
        {
            var cols = $"{it.Qty,4} {Fmt(it.Revenue),12}";
            AddRRow(doc, it.Name, 22, cols);
        }
        AddRSep(doc);
        AddRLine(doc, "");

        // 6. CLEARANCE SIGN-OFF
        AddRLine(doc, " END OF DAY AUDIT CLEARANCE", true);
        AddRSep(doc);
        AddRLine(doc, " Supervisor / Manager Signature:");
        AddRLine(doc, " ______________________________________");
        AddRLine(doc, "");
        AddRLine(doc, " Lead Cashier Signature:");
        AddRLine(doc, " ______________________________________");
        AddRSep(doc, true);
        AddRLine(doc, CT("*** END OF DAY COMPLETED ***"));

        ShowPreview(doc, isToday ? "End of Day Report" : "Sales Analysis Report");
    }

    // ─── PRINT: 2. BY WAITER SETTLEMENT SLIP ───

    private void PrintByWaiter(List<Order> baseOrders)
    {
        var orders = baseOrders;
        int? targetWid = null;
        string? waiterName = null;

        if (WaiterCombo?.SelectedItem is ComboBoxItem wi)
        {
            var tag = wi.Tag?.ToString();
            if (tag != "__all__" && int.TryParse(tag, out var wid))
            {
                targetWid = wid;
                waiterName = wi.Content?.ToString();
                orders = orders.Where(o => o.WaiterId == wid).ToList();
            }
        }

        if (WaiterCashierCrossCombo?.SelectedItem is ComboBoxItem crossCi && int.TryParse(crossCi.Tag?.ToString(), out var crossCid))
        {
            orders = orders.Where(o => o.UserId == crossCid).ToList();
        }

        var doc = CreateReceiptDoc();
        string shiftText = _activeShift switch { "morning" => "Morning Shift", "evening" => "Evening/Lounge Shift", _ => "All Shifts" };

        AddRLine(doc, CT(_settings?.BusinessNameLine1 ?? "Tama's Palace Lounge"), true);
        AddRLine(doc, CT("WAITER END OF DAY REPORT"), true);
        AddRLine(doc, CT($"Date: {_filterFrom:MMM dd, yyyy} | Shift: {shiftText}"));
        AddRLine(doc, CT($"Printed: {DateTime.Now:MMM dd HH:mm} | Auditor: {App.CurrentUser?.Name ?? "Admin"}"));
        AddRSep(doc, true);

        if (targetWid.HasValue)
        {
            // SINGLE WAITER SETTLEMENT SLIP
            AddRLine(doc, $" WAITER: {waiterName?.ToUpper()}", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Total Table Slips",-24} {orders.Count,14}");
            AddRLine(doc, $" {"Total Revenue",-24} {Fmt(orders.Sum(o => o.Total)),14}", true);
            AddRSep(doc);

            AddRLine(doc, "");
            AddRLine(doc, " REMITTANCE BREAKDOWN", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Cash to Hand Over",-24} {Fmt(CalculateCash(orders)),14}", true);
            AddRLine(doc, $" {"POS Terminal Slips",-24} {Fmt(CalculatePos(orders)),14}");
            AddRLine(doc, $" {"Bank Transfers",-24} {Fmt(CalculateTransfer(orders)),14}");
            AddRSep(doc);
            AddRLine(doc, $" {"TOTAL REMITTANCE",-24} {Fmt(orders.Sum(o => o.Total)),14}", true);
            AddRSep(doc);

            // Products Sold Breakdown
            var products = orders.SelectMany(o => o.Items)
                .GroupBy(i => i.InventoryItem?.Name ?? i.Name ?? "Item")
                .Select(g => new { Name = g.Key, Qty = g.Sum(x => x.Quantity), Subtotal = g.Sum(x => x.Price * x.Quantity) })
                .OrderByDescending(x => x.Qty).ToList();

            if (products.Any())
            {
                AddRLine(doc, "");
                AddRLine(doc, " PRODUCTS SOLD BREAKDOWN", true);
                AddRSep(doc);
                AddRLine(doc, $" {"Product / Item",-20} {"Qty",4} {"Subtotal",14}");
                AddRSep(doc);
                foreach (var p in products.Take(25))
                {
                    var cols = $"{p.Qty,4} {Fmt(p.Subtotal),14}";
                    AddRRow(doc, p.Name, 20, cols);
                }
                AddRSep(doc);
            }

            // Slips Listing
            AddRLine(doc, "");
            AddRLine(doc, " COMPLETED TABLE ORDERS", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Order#",-14} {"Time",-8} {"Pay",-8} {"Total",8}");
            AddRSep(doc);
            foreach (var order in orders.OrderByDescending(o => o.CreatedAt).Take(40))
            {
                var num = order.OrderNumber.Length > 12 ? order.OrderNumber[^12..] : order.OrderNumber;
                var pay = (order.PaymentMethod ?? "-") switch { "cash" => "Cash", "transfer" => "Xfer", "pos" => "POS", "cash_transfer" => "C+Xfer", "cash_pos" => "C+POS", var x => x };
                var cols = $"{order.CreatedAt:HH:mm,-8} {pay,-8} {Fmt(order.Total),8}";
                AddRRow(doc, num, 12, cols);
            }
            AddRSep(doc);
        }
        else
        {
            // COMPARATIVE ALL WAITERS SUMMARY
            AddRLine(doc, " ALL ROAMING WAITERS COMPARATIVE SUMMARY", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Waiter",-12} {"Slips",5} {"Cash Remit",11} {"Total Rev",10}");
            AddRSep(doc);

            var groups = orders
                .GroupBy(o => new { o.WaiterId, Name = string.IsNullOrWhiteSpace(o.WaiterName) ? "Unassigned" : o.WaiterName })
                .OrderByDescending(g => g.Sum(o => o.Total));

            foreach (var wg in groups)
            {
                var wList = wg.ToList();
                var cols = $"{wList.Count,5} {Fmt(CalculateCash(wList)),11} {Fmt(wList.Sum(o => o.Total)),10}";
                AddRRow(doc, wg.Key.Name, 12, cols);
            }
            AddRSep(doc);
            AddRLine(doc, $" {"TOTAL ALL WAITERS",-18} {orders.Count,5} {Fmt(orders.Sum(o => o.Total)),15}", true);
            AddRSep(doc);
        }

        AddRLine(doc, "");
        AddRLine(doc, " CLEARANCE & REMITTANCE SIGN-OFF", true);
        AddRSep(doc);
        AddRLine(doc, " Waiter Signature:");
        AddRLine(doc, " ______________________________________");
        AddRLine(doc, "");
        AddRLine(doc, " Auditor / Manager Signature:");
        AddRLine(doc, " ______________________________________");
        AddRSep(doc, true);
        AddRLine(doc, CT("*** END OF WAITER SLIP ***"));
        AddRLine(doc, CT("Built by imax Digital Fusion - 2348033697365"));

        ShowPreview(doc, targetWid.HasValue ? $"Waiter Settlement: {waiterName}" : "Waiters End of Day Summary");
    }

    // ─── PRINT: 3. BY CASHIER BALANCING SLIP ───

    private void PrintByCashier(List<Order> baseOrders, Dictionary<int, string> userLookup)
    {
        var orders = baseOrders;
        int? targetCid = null;
        string? cashierName = null;

        if (CashierCombo?.SelectedItem is ComboBoxItem ci)
        {
            var tag = ci.Tag?.ToString();
            if (tag != "__all__" && int.TryParse(tag, out var cid))
            {
                targetCid = cid;
                cashierName = ci.Content?.ToString();
                orders = orders.Where(o => o.UserId == cid).ToList();
            }
        }

        if (CashierWaiterCrossCombo?.SelectedItem is ComboBoxItem crossWi && int.TryParse(crossWi.Tag?.ToString(), out var crossWid))
        {
            orders = orders.Where(o => o.WaiterId == crossWid).ToList();
        }

        var doc = CreateReceiptDoc();
        string shiftText = _activeShift switch { "morning" => "Morning Shift", "evening" => "Evening/Lounge Shift", _ => "All Shifts" };

        AddRLine(doc, CT(_settings?.BusinessNameLine1 ?? "Tama's Palace Lounge"), true);
        AddRLine(doc, CT("CASHIER END OF DAY BALANCING"), true);
        AddRLine(doc, CT($"Date: {_filterFrom:MMM dd, yyyy} | Shift: {shiftText}"));
        AddRLine(doc, CT($"Printed: {DateTime.Now:MMM dd HH:mm} | Supervisor: {App.CurrentUser?.Name ?? "Admin"}"));
        AddRSep(doc, true);

        if (targetCid.HasValue)
        {
            // SINGLE CASHIER BALANCING SLIP
            AddRLine(doc, $" CASHIER: {cashierName?.ToUpper()}", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Total Orders Processed",-24} {orders.Count,14}");
            AddRLine(doc, $" {"Total Gross Billed",-24} {Fmt(orders.Sum(o => o.Total)),14}", true);
            AddRSep(doc);

            AddRLine(doc, "");
            AddRLine(doc, " CASH DRAWER RECONCILIATION", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Physical Cash in Drawer",-24} {Fmt(CalculateCash(orders)),14}", true);
            AddRLine(doc, $" {"POS Terminal Total",-24} {Fmt(CalculatePos(orders)),14}");
            AddRLine(doc, $" {"Verified Bank Transfers",-24} {Fmt(CalculateTransfer(orders)),14}");
            AddRSep(doc);
            AddRLine(doc, $" {"TOTAL DRAWER CLOSING",-24} {Fmt(orders.Sum(o => o.Total)),14}", true);
            AddRSep(doc);

            // Waiters served through this cashier
            var waiters = orders.GroupBy(o => string.IsNullOrWhiteSpace(o.WaiterName) ? "Unassigned" : o.WaiterName)
                                .Select(g => new { Name = g.Key, Orders = g.Count(), Total = g.Sum(o => o.Total) })
                                .OrderByDescending(g => g.Total).ToList();

            if (waiters.Any())
            {
                AddRLine(doc, "");
                AddRLine(doc, " WAITERS SERVED BY THIS CASHIER", true);
                AddRSep(doc);
                AddRLine(doc, $" {"Waiter Name",-20} {"Orders",5} {"Total (₦)",13}");
                AddRSep(doc);
                foreach (var w in waiters)
                {
                    var cols = $"{w.Orders,5} {Fmt(w.Total),13}";
                    AddRRow(doc, w.Name, 20, cols);
                }
                AddRSep(doc);
            }

            // Orders list
            AddRLine(doc, "");
            AddRLine(doc, " PROCESSED ORDERS AUDIT", true);
            AddRSep(doc);
            AddRLine(doc, $" {"#Order",-14} {"Time",-8} {"Pay",-8} {"Total",8}");
            AddRSep(doc);
            foreach (var order in orders.OrderByDescending(o => o.CreatedAt).Take(40))
            {
                var num = order.OrderNumber.Length > 12 ? order.OrderNumber[^12..] : order.OrderNumber;
                var pay = (order.PaymentMethod ?? "-") switch { "cash" => "Cash", "transfer" => "Xfer", "pos" => "POS", "cash_transfer" => "C+Xfer", "cash_pos" => "C+POS", var x => x };
                var cols = $"{order.CreatedAt:HH:mm,-8} {pay,-8} {Fmt(order.Total),8}";
                AddRRow(doc, num, 12, cols);
            }
            AddRSep(doc);
        }
        else
        {
            // COMPARATIVE ALL CASHIERS SUMMARY
            AddRLine(doc, " ALL CASHIERS BALANCING SUMMARY", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Cashier",-12} {"Orders",6} {"Drawer Cash",10} {"Total Rev",10}");
            AddRSep(doc);

            var groups = orders
                .Where(o => o.UserId.HasValue)
                .GroupBy(o => o.UserId!.Value)
                .OrderByDescending(g => g.Sum(o => o.Total));

            foreach (var cg in groups)
            {
                var cList = cg.ToList();
                var nm = userLookup.TryGetValue(cg.Key, out var n) ? n : $"User #{cg.Key}";
                var cols = $"{cList.Count,6} {Fmt(CalculateCash(cList)),10} {Fmt(cList.Sum(o => o.Total)),10}";
                AddRRow(doc, nm, 12, cols);
            }
            AddRSep(doc);
            AddRLine(doc, $" {"TOTAL ALL CASHIERS",-18} {orders.Count,6} {Fmt(orders.Sum(o => o.Total)),14}", true);
            AddRSep(doc);
        }

        AddRLine(doc, "");
        AddRLine(doc, " DRAWER BALANCING & HANDOVER SIGN-OFF", true);
        AddRSep(doc);
        AddRLine(doc, " Cashier Signature:");
        AddRLine(doc, " ______________________________________");
        AddRLine(doc, "");
        AddRLine(doc, " Supervisor / Manager Signature:");
        AddRLine(doc, " ______________________________________");
        AddRSep(doc, true);
        AddRLine(doc, CT("*** END OF CASHIER SLIP ***"));
        AddRLine(doc, CT("Built by imax Digital Fusion - 2348033697365"));

        ShowPreview(doc, targetCid.HasValue ? $"Cashier Balancing: {cashierName}" : "Cashiers Balancing Summary");
    }

    // ─── PRINT: 4. BY ITEM REPORT ───

    private void PrintByItem(List<Order> orders)
    {
        var doc = CreateReceiptDoc();
        AddRLine(doc, CT(_settings?.BusinessNameLine1 ?? "Tama's Palace Lounge"), true);

        string? selectedItemKey = null;
        string? selectedItemLabel = null;
        if (ItemList.SelectedItem is ListBoxItem item)
        {
            var tag = item.Tag?.ToString();
            if (tag != "__all__")
            {
                selectedItemKey = tag;
                selectedItemLabel = item.Content?.ToString();
            }
        }

        if (selectedItemKey != null && int.TryParse(selectedItemKey, out var itemId))
        {
            var title = $"PRODUCT AUDIT: {selectedItemLabel?.ToUpper()}";
            AddRLine(doc, CT(title), true);
            AddRLine(doc, CT($"{_filterFrom:MMM dd} - {_filterTo:MMM dd, yyyy}"));
            AddRSep(doc, true);
            AddRLine(doc, $"{"Date",-5} {"Order#",-8} {"Price",10} {"Qty",3} {"Total",12}");
            AddRSep(doc);

            var itemOrders = orders.Where(o => o.Items.Any(i => i.InventoryItemId == itemId)).ToList();
            int totalQty = 0; decimal totalRev = 0;
            foreach (var order in itemOrders.OrderByDescending(o => o.CreatedAt))
            {
                var oiList = order.Items.Where(i => i.InventoryItemId == itemId).ToList();
                foreach (var oi in oiList)
                {
                    var qty = oi.Quantity;
                    var rev = oi.Price * oi.Quantity;
                    totalQty += qty; totalRev += rev;
                    var num = order.OrderNumber.Length > 8 ? order.OrderNumber[^8..] : order.OrderNumber;
                    var cols = $"{num,-8} {Fmt(oi.Price),10} {qty,3} {Fmt(rev),12}";
                    AddRRow(doc, order.CreatedAt.ToString("MM/dd"), 4, cols);
                }
            }
            AddRSep(doc);
            AddRLine(doc, $" {"TOTAL",-25} {totalQty,3} {Fmt(totalRev),12}", true);
            AddRSep(doc);
            AddRLine(doc, $" Total orders containing item: {itemOrders.Count}");
        }
        else
        {
            AddRLine(doc, CT("PRODUCT SALES VOLUME REPORT"), true);
            AddRLine(doc, CT($"{_filterFrom:MMM dd} - {_filterTo:MMM dd, yyyy}"));
            AddRSep(doc, true);
            AddRLine(doc, $" {"Item Name",-14} {"Price",10} {"Qty",3} {"Revenue",11}");
            AddRSep(doc);

            var itemStatsQuery = orders
                .SelectMany(o => o.Items)
                .GroupBy(i => new { i.InventoryItemId, Name = i.InventoryItem?.Name ?? i.Name ?? $"Item #{i.InventoryItemId}", i.Price })
                .Select(g => new { g.Key.Name, g.Key.Price, Qty = g.Sum(i => i.Quantity), Revenue = g.Sum(i => i.Price * i.Quantity) });

            string sort = (ItemSortCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "az";
            itemStatsQuery = sort switch
            {
                "az" => itemStatsQuery.OrderBy(x => x.Name),
                "za" => itemStatsQuery.OrderByDescending(x => x.Name),
                "rev_desc" => itemStatsQuery.OrderByDescending(x => x.Revenue),
                "rev_asc" => itemStatsQuery.OrderBy(x => x.Revenue),
                _ => itemStatsQuery.OrderBy(x => x.Name)
            };

            var itemStats = itemStatsQuery.ToList();
            foreach (var it in itemStats)
            {
                var cols = $"{Fmt(it.Price),10} {it.Qty,3} {Fmt(it.Revenue),11}";
                AddRRow(doc, it.Name, 14, cols);
            }
            AddRSep(doc);
            AddRLine(doc, $"{"TOTAL",-25} {itemStats.Sum(i => i.Qty),3} {Fmt(itemStats.Sum(i => i.Revenue)),12}", true);
            AddRSep(doc);
            AddRLine(doc, $" Total distinct items sold: {itemStats.Select(s => s.Name).Distinct().Count()}");
        }

        AddRSep(doc, true);
        AddRLine(doc, CT($"Audited By: {App.CurrentUser?.Name ?? "Admin"}"));
        AddRLine(doc, CT($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}"));
        AddRSep(doc, true);

        ShowPreview(doc, selectedItemKey != null ? $"Item: {selectedItemLabel}" : "Product Sales Report");
    }

    private void ShowPreview(FlowDocument doc, string title)
    {
        var preview = new ReceiptPreviewWindow(doc, title);
        preview.Owner = this;
        preview.ShowDialog();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
