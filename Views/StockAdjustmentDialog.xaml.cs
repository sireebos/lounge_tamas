using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using RestaurantManager.Models;

namespace RestaurantManager.Views
{
    public partial class StockAdjustmentDialog : Window
    {
        private readonly List<InventoryItem> _items;
        private readonly bool _isRestock;

        public int SelectedItemId { get; private set; }
        public string SelectedItemName { get; private set; } = string.Empty;
        public int Quantity { get; private set; }
        public string Reason { get; private set; } = string.Empty;

        public StockAdjustmentDialog(List<InventoryItem> items, bool isRestock)
        {
            InitializeComponent();
            _items = items;
            _isRestock = isRestock;

            if (!isRestock)
            {
                DialogTitleText.Text = "Log Stock Wastage / Damage";
                DialogSubtitleText.Text = "Record spoiled, damaged, or spilled inventory units";
                ReasonInput.Text = "Kitchen spoilage / damage";
                ConfirmBtn.Content = "⚠️ Log Wastage";
            }

            ItemComboBox.ItemsSource = _items;
            if (_items.Any())
            {
                ItemComboBox.SelectedIndex = 0;
            }
        }

        private void ItemComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ItemComboBox.SelectedItem is InventoryItem item)
            {
                CurrentStockLabel.Text = $"Current Stock: {item.Quantity} {item.Unit} (Unit Price: ₦{item.SellingPrice:N0})";
            }
        }

        private void ConfirmBtn_Click(object sender, RoutedEventArgs e)
        {
            if (ItemComboBox.SelectedItem is not InventoryItem item)
            {
                MessageBox.Show("Please select an inventory item.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(QuantityInput.Text.Trim(), out var qty) || qty <= 0)
            {
                MessageBox.Show("Please enter a valid positive number for quantity.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!_isRestock && qty > item.Quantity)
            {
                MessageBox.Show($"Cannot record wastage of {qty}. Current stock on hand is only {item.Quantity}.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SelectedItemId = item.Id;
            SelectedItemName = item.Name;
            Quantity = qty;
            Reason = string.IsNullOrWhiteSpace(ReasonInput.Text) ? (_isRestock ? "Stock Intake" : "Wastage") : ReasonInput.Text.Trim();

            DialogResult = true;
            Close();
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Input_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                ConfirmBtn_Click(this, new RoutedEventArgs());
            }
            else if (e.Key == System.Windows.Input.Key.Escape)
            {
                CancelBtn_Click(this, new RoutedEventArgs());
            }
        }

        private void Header_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }
    }
}
