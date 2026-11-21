using System;
using System.Windows;
using System.Windows.Controls;
using RestaurantManager.Models;

namespace RestaurantManager.Views
{
    public partial class PaymentSettlementWindow : Window
    {
        private readonly OrderTabModel _tab;
        private readonly decimal _subtotal;
        private readonly decimal _discount;
        private readonly decimal _grandTotal;

        public string SelectedPaymentMethod { get; private set; } = "cash";
        public bool ShouldPrintReceipt => PrintReceiptCheckBox.IsChecked == true;
        public string OrderNotes { get; private set; } = string.Empty;

        public PaymentSettlementWindow(OrderTabModel tab, decimal subtotal, decimal discount, decimal grandTotal)
        {
            InitializeComponent();
            _tab = tab;
            _subtotal = subtotal;
            _discount = discount;
            _grandTotal = grandTotal;

            SubtitleText.Text = $"{tab.TableNumber} • Assigned Waiter: {tab.WaiterName}";
            TotalPayableText.Text = $"₦{grandTotal:N0}";
            TenderedInput.Text = $"{grandTotal:N0}";
            UpdateChange();
        }

        private void TenderedInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateChange();
        }

        private void UpdateChange()
        {
            if (ChangeDueText == null) return;

            var text = TenderedInput.Text.Replace(",", "").Trim();
            if (decimal.TryParse(text, out var tendered))
            {
                var change = tendered - _grandTotal;
                if (change >= 0)
                {
                    ChangeDueText.Text = $"₦{change:N0}";
                    ChangeDueText.Foreground = System.Windows.Media.Brushes.ForestGreen;
                }
                else
                {
                    ChangeDueText.Text = $"-₦{Math.Abs(change):N0} (Short)";
                    ChangeDueText.Foreground = System.Windows.Media.Brushes.Crimson;
                }
            }
            else
            {
                ChangeDueText.Text = "₦0";
            }
        }

        private void ConfirmBtn_Click(object sender, RoutedEventArgs e)
        {
            if (PayCashRadio.IsChecked == true) SelectedPaymentMethod = "cash";
            else if (PayPosRadio.IsChecked == true) SelectedPaymentMethod = "pos";
            else if (PayTransferRadio.IsChecked == true) SelectedPaymentMethod = "transfer";

            DialogResult = true;
            Close();
        }

        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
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
