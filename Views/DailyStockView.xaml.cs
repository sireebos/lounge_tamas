using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using RestaurantManager.Models;
using RestaurantManager.Services;

namespace RestaurantManager.Views
{
    public partial class DailyStockView : UserControl
    {
        private readonly InventoryReconciliationService _reconciliationService;
        private readonly IInventoryService _inventoryService;
        private List<DailyStockSnapshot> _currentSnapshots = new();

        public DailyStockView()
        {
            InitializeComponent();

            _reconciliationService = App.ServiceProvider!.GetRequiredService<InventoryReconciliationService>();
            _inventoryService = App.ServiceProvider!.GetRequiredService<IInventoryService>();

            StockDatePicker.SelectedDate = DateTime.Today;
            Loaded += (s, e) => LoadDailyStock();
        }

        public async void LoadDailyStock()
        {
            try
            {
                var date = StockDatePicker.SelectedDate ?? DateTime.Today;
                _currentSnapshots = await _reconciliationService.GenerateDailyStockReportAsync(date);

                var unitsSold = _currentSnapshots.Sum(s => s.QuantitySold);
                var unitsAdded = _currentSnapshots.Sum(s => s.AddedStock);
                var unitsWasted = _currentSnapshots.Sum(s => s.WastageOrDamage);
                var expectedRev = _currentSnapshots.Sum(s => s.ExpectedRevenue);
                var actualRev = _currentSnapshots.Sum(s => s.ActualRevenue);

                KpiUnitsSold.Text = unitsSold.ToString();
                KpiUnitsAdded.Text = $"+{unitsAdded}";
                KpiUnitsWasted.Text = $"-{unitsWasted}";
                KpiExpectedRev.Text = $"₦{expectedRev:N0}";

                var diff = actualRev - expectedRev;
                if (Math.Abs(diff) < 1.0m)
                {
                    KpiDiscrepancy.Text = "✓ In Perfect Balance";
                    KpiDiscrepancy.Foreground = System.Windows.Media.Brushes.ForestGreen;
                    KpiDiscrepancySub.Text = "Depleted stock matches collected revenue";
                }
                else if (diff > 0)
                {
                    KpiDiscrepancy.Text = $"+₦{diff:N0} Surplus";
                    KpiDiscrepancy.Foreground = System.Windows.Media.Brushes.SteelBlue;
                    KpiDiscrepancySub.Text = "Actual revenue exceeds expected item baseline";
                }
                else
                {
                    KpiDiscrepancy.Text = $"-₦{Math.Abs(diff):N0} Variance";
                    KpiDiscrepancy.Foreground = System.Windows.Media.Brushes.Crimson;
                    KpiDiscrepancySub.Text = "Discrepancy between stock sold & recorded cash";
                }

                StockSheetDataGrid.ItemsSource = _currentSnapshots;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to generate daily stock reconciliation: {ExceptionHelper.FormatDetailedMessage(ex)}", "Stock Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StockDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded)
            {
                LoadDailyStock();
            }
        }

        private async void RestockIntakeBtn_Click(object sender, RoutedEventArgs e)
        {
            var items = await _inventoryService.GetInventoryItemsAsync();
            var dialog = new StockAdjustmentDialog(items, isRestock: true);
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    await _reconciliationService.RecordStockAdjustmentAsync(dialog.SelectedItemId, dialog.Quantity, $"Intake Restock: {dialog.Reason}");
                    MessageBox.Show($"Successfully recorded +{dialog.Quantity} intake for '{dialog.SelectedItemName}'.", "Restock Logged", MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadDailyStock();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ExceptionHelper.FormatDetailedMessage(ex), "Adjustment Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void LogWastageBtn_Click(object sender, RoutedEventArgs e)
        {
            var items = await _inventoryService.GetInventoryItemsAsync();
            var dialog = new StockAdjustmentDialog(items, isRestock: false);
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    await _reconciliationService.RecordStockAdjustmentAsync(dialog.SelectedItemId, -dialog.Quantity, $"Wastage/Damage: {dialog.Reason}");
                    MessageBox.Show($"Successfully recorded -{dialog.Quantity} wastage for '{dialog.SelectedItemName}'.", "Wastage Logged", MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadDailyStock();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ExceptionHelper.FormatDetailedMessage(ex), "Adjustment Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private async void SaveSnapshotBtn_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var date = StockDatePicker.SelectedDate ?? DateTime.Today;
                await _reconciliationService.SaveDailyStockSnapshotAsync(date);
                MessageBox.Show($"End-of-Day Stock Balance Sheet for {date:dd-MMM-yyyy} has been successfully locked and saved to database!\nClosing stock numbers are now set as Opening Stock for the next business day.",
                    "Day-End Reconciliation Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving day-end snapshot: {ExceptionHelper.FormatDetailedMessage(ex)}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportCsvBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!_currentSnapshots.Any())
            {
                MessageBox.Show("No stock data available to export.", "Export Notice", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "CSV File (*.csv)|*.csv",
                    FileName = $"Daily_Stock_Sheet_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
                };

                if (sfd.ShowDialog() == true)
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Item Name,Opening Stock,Added Intake,Quantity Sold,Wastage/Damage,Closing Stock,Selling Price (NGN),Expected Revenue (NGN),Actual Revenue (NGN)");

                    foreach (var s in _currentSnapshots)
                    {
                        sb.AppendLine($"\"{s.ItemName}\",{s.OpeningStock},{s.AddedStock},{s.QuantitySold},{s.WastageOrDamage},{s.ClosingStock},{s.UnitPrice},{s.ExpectedRevenue},{s.ActualRevenue}");
                    }

                    File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                    MessageBox.Show($"Stock sheet exported successfully to:\n{sfd.FileName}", "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export stock sheet: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
