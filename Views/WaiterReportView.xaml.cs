using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManager.Models;
using RestaurantManager.Services;

namespace RestaurantManager.Views
{
    public partial class WaiterReportView : UserControl
    {
        private const int RW = 42;
        private readonly IOrderService _orderService;
        private readonly IWaiterService _waiterService;
        private readonly IUserService _userService;
        private List<WaiterDailySummary> _currentSummaries = new();
        private BrandingSettings _settings = new();

        public WaiterReportView()
        {
            InitializeComponent();

            _orderService = App.ServiceProvider!.GetRequiredService<IOrderService>();
            _waiterService = App.ServiceProvider!.GetRequiredService<IWaiterService>();
            _userService = App.ServiceProvider!.GetRequiredService<IUserService>();

            ReportDatePicker.SelectedDate = DateTime.Today;
            InitFilters();
            Loaded += async (s, e) =>
            {
                try { _settings = await App.BrandingService!.GetSettingsAsync(); } catch { }
                LoadReport();
            };
        }

        private async void InitFilters()
        {
            try
            {
                var waiters = await _waiterService.GetAllWaitersAsync();
                var list = new List<Waiter> { new Waiter { Id = 0, Name = "All Waiters", Code = "ALL" } };
                list.AddRange(waiters);
                WaiterFilterComboBox.ItemsSource = list;
                WaiterFilterComboBox.SelectedIndex = 0;

                var users = await _userService.GetAllUsersAsync();
                var userList = new List<User> { new User { Id = 0, Name = "All Cashiers / Operators", Role = "all" } };
                userList.AddRange(users);
                CashierFilterComboBox.ItemsSource = userList;
                CashierFilterComboBox.SelectedIndex = 0;
            }
            catch
            {
                // Ignore
            }
        }

        public async void LoadReport()
        {
            try
            {
                var date = ReportDatePicker.SelectedDate ?? DateTime.Today;

                int? waiterId = null;
                if (WaiterFilterComboBox.SelectedValue is int wid && wid > 0)
                {
                    waiterId = wid;
                }

                int? cashierId = null;
                if (CashierFilterComboBox.SelectedValue is int cid && cid > 0)
                {
                    cashierId = cid;
                }

                string? shift = null;
                if (ShiftComboBox.SelectedItem is ComboBoxItem item)
                {
                    var content = item.Content.ToString();
                    if (content == "Morning Shift") shift = "Morning";
                    else if (content == "Evening / Lounge Shift") shift = "Evening";
                }

                _currentSummaries = await _orderService.GetWaiterDailyReportAsync(date, waiterId, shift, cashierId);

                // Update KPIs
                var totalRev = _currentSummaries.Sum(s => s.TotalRevenue);
                var totalOrders = _currentSummaries.Sum(s => s.TotalOrders);
                var cash = _currentSummaries.Sum(s => s.CashAmount);
                var pos = _currentSummaries.Sum(s => s.PosAmount);
                var transfer = _currentSummaries.Sum(s => s.TransferAmount);

                KpiTotalRevenue.Text = $"₦{totalRev:N0}";
                KpiTotalOrders.Text = totalOrders.ToString();
                KpiCash.Text = $"₦{cash:N0}";
                KpiPos.Text = $"₦{pos:N0}";
                KpiTransfer.Text = $"₦{transfer:N0}";

                WaitersDataGrid.ItemsSource = _currentSummaries;

                if (_currentSummaries.Any())
                {
                    WaitersDataGrid.SelectedIndex = 0;
                }
                else
                {
                    SelectedWaiterLabel.Text = "No completed waiter orders found for selected date, shift, and cashier.";
                    ItemsSoldDataGrid.ItemsSource = null;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to generate waiter report: {ex.Message}", "Report Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                LoadReport();
            }
        }

        private void RefreshBtn_Click(object sender, RoutedEventArgs e) => LoadReport();

        private void WaitersDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (WaitersDataGrid.SelectedItem is WaiterDailySummary selected)
            {
                SelectedWaiterLabel.Text = $"Products sold by: {selected.WaiterName} (Total: {selected.ItemsSold.Sum(i => i.Quantity)} items)";
                ItemsSoldDataGrid.ItemsSource = selected.ItemsSold;
            }
        }

        // ─── 80MM THERMAL SLIP PRINTING ───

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

        private void PrintWaiterSlip_Click(object sender, RoutedEventArgs e)
        {
            if (!_currentSummaries.Any())
            {
                MessageBox.Show("No waiter sales data available for the selected date and filters.", "Print Notice", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var date = ReportDatePicker.SelectedDate ?? DateTime.Today;
            string shiftLabel = (ShiftComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "All Shifts";
            string cashierLabel = (CashierFilterComboBox.SelectedItem as User)?.Name ?? "All Cashiers";

            // If a single waiter is highlighted, print individual clearance slip; otherwise print comparative summary
            var selectedWaiter = WaitersDataGrid.SelectedItem as WaiterDailySummary ?? _currentSummaries.First();

            var doc = CreateReceiptDoc();
            AddRLine(doc, CT(_settings?.BusinessNameLine1 ?? "Tama's Palace Lounge"), true);
            if (!string.IsNullOrWhiteSpace(_settings?.BusinessNameLine2))
                AddRLine(doc, CT(_settings.BusinessNameLine2));

            AddRLine(doc, CT("WAITER END OF DAY REPORT"), true);
            AddRLine(doc, CT($"Date: {date:MMM dd, yyyy} | Shift: {shiftLabel}"));
            AddRLine(doc, CT($"Generated: {DateTime.Now:MMM dd, yyyy HH:mm}"));
            AddRLine(doc, CT($"Audited By: {App.CurrentUser?.Name ?? "Admin"}"));
            AddRSep(doc, true);

            AddRLine(doc, $" WAITER: {selectedWaiter.WaiterName.ToUpper()}", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Total Orders",-24} {selectedWaiter.TotalOrders,14}");
            AddRLine(doc, $" {"Total Revenue",-24} {Fmt(selectedWaiter.TotalRevenue),14}", true);
            AddRSep(doc);

            AddRLine(doc, "");
            AddRLine(doc, " REMITTANCE BREAKDOWN", true);
            AddRSep(doc);
            AddRLine(doc, $" {"Cash to Remit",-24} {Fmt(selectedWaiter.CashAmount),14}", true);
            AddRLine(doc, $" {"POS Terminal Slips",-24} {Fmt(selectedWaiter.PosAmount),14}");
            AddRLine(doc, $" {"Bank Transfers",-24} {Fmt(selectedWaiter.TransferAmount),14}");
            AddRSep(doc);
            AddRLine(doc, $" {"TOTAL REMITTANCE",-24} {Fmt(selectedWaiter.TotalRevenue),14}", true);
            AddRSep(doc);

            if (selectedWaiter.ItemsSold.Any())
            {
                AddRLine(doc, "");
                AddRLine(doc, " PRODUCTS SOLD BREAKDOWN", true);
                AddRSep(doc);
                AddRLine(doc, $" {"Product / Item",-20} {"Qty",4} {"Subtotal",14}");
                AddRSep(doc);
                foreach (var item in selectedWaiter.ItemsSold.Take(25))
                {
                    var cols = $"{item.Quantity,4} {Fmt(item.Subtotal),14}";
                    AddRRow(doc, item.ItemName, 20, cols);
                }
                AddRSep(doc);
                AddRLine(doc, $" {"TOTAL ITEMS SOLD",-24} {selectedWaiter.ItemsSold.Sum(i => i.Quantity),14}", true);
                AddRSep(doc);
            }

            AddRLine(doc, "");
            AddRLine(doc, " CLEARANCE & SIGN-OFF", true);
            AddRSep(doc);
            AddRLine(doc, " Waiter Signature:");
            AddRLine(doc, " ______________________________________");
            AddRLine(doc, "");
            AddRLine(doc, " Cashier / Manager Signature:");
            AddRLine(doc, " ______________________________________");
            AddRSep(doc, true);
            AddRLine(doc, CT("*** END OF WAITER REPORT ***"));
            AddRLine(doc, CT("Built by imax Digital Fusion - 2348033697365"));

            var preview = new ReceiptPreviewWindow(doc, $"Waiter EOD: {selectedWaiter.WaiterName}");
            preview.Owner = Window.GetWindow(this);
            preview.ShowDialog();
        }

        private void ExportCsvBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!_currentSummaries.Any())
            {
                MessageBox.Show("No data available to export.", "Export Notice", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "CSV File (*.csv)|*.csv",
                    FileName = $"Waiter_Sales_Report_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                };

                if (sfd.ShowDialog() == true)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Waiter Name,Total Orders,Cash (NGN),POS (NGN),Transfer (NGN),Total Revenue (NGN)");

                    foreach (var s in _currentSummaries)
                    {
                        sb.AppendLine($"\"{s.WaiterName}\",{s.TotalOrders},{s.CashAmount},{s.PosAmount},{s.TransferAmount},{s.TotalRevenue}");
                    }

                    sb.AppendLine();
                    sb.AppendLine("DRILLDOWN BY ITEMS SOLD");
                    sb.AppendLine("Waiter Name,Product Name,Quantity Sold,Subtotal (NGN)");

                    foreach (var s in _currentSummaries)
                    {
                        foreach (var item in s.ItemsSold)
                        {
                            sb.AppendLine($"\"{s.WaiterName}\",\"{item.ItemName}\",{item.Quantity},{item.Subtotal}");
                        }
                    }

                    File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show($"Report exported successfully to:\n{sfd.FileName}", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export report: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
