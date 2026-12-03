using System;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using RestaurantManager.Models;

namespace RestaurantManager.Services.Infrastructure
{
    public class ReceiptPrinterService
    {
        public static string GenerateReceiptText(Order order, BrandingSettings branding, string operatorName)
        {
            var sb = new StringBuilder();
            sb.AppendLine("========================================");
            sb.AppendLine((branding?.BusinessNameLine1 ?? "TAMA'S LOUNGE").ToUpperInvariant());
            sb.AppendLine(branding?.BusinessNameLine2 ?? "");
            sb.AppendLine(branding?.ReceiptHeader ?? "");
            sb.AppendLine("========================================");
            sb.AppendLine($"Order #:      {order.OrderNumber}");
            sb.AppendLine($"Date & Time:  {order.CreatedAt:dd-MMM-yyyy HH:mm}");
            sb.AppendLine($"Table:        {order.TableNumber}");
            sb.AppendLine($"Assigned Waiter: {order.WaiterName}");
            sb.AppendLine($"Cashier / Op: {operatorName}");
            sb.AppendLine($"Payment:      {order.PaymentMethod?.ToUpperInvariant() ?? "CASH"}");
            sb.AppendLine("----------------------------------------");

            foreach (var it in order.Items ?? (System.Collections.Generic.IEnumerable<OrderItem>)Array.Empty<OrderItem>())
            {
                var name = it.ItemName;
                sb.AppendLine(name);

                var lineTotal = it.Price * it.Quantity;
                var leftCol = $"    {it.Quantity} x {it.Price:N2}";
                var rightCol = $"{lineTotal:N2}";
                var spaces = Math.Max(1, 39 - leftCol.Length - rightCol.Length);
                sb.AppendLine($"{leftCol}{new string(' ', spaces)}{rightCol}");

                if (!string.IsNullOrWhiteSpace(it.Notes))
                {
                    sb.AppendLine($"      * Note: {it.Notes}");
                }
            }

            sb.AppendLine("----------------------------------------");
            sb.AppendLine(string.Format("{0,-26} {1,11:N0}", "SUBTOTAL:", order.Subtotal));
            if (order.Discount > 0)
            {
                sb.AppendLine(string.Format("{0,-26} -{1,10:N0}", "DISCOUNT:", order.Discount));
            }
            sb.AppendLine(string.Format("{0,-26} {1,11}", "TOTAL:", $"{branding.CurrencySymbol}{order.Total:N0}"));
            sb.AppendLine("========================================");
            sb.AppendLine(branding.ReceiptFooter);
            sb.AppendLine("----------------------------------------");
            sb.AppendLine("      Built by imax Digital Fusion      ");
            sb.AppendLine("             2348033697365              ");
            sb.AppendLine("========================================");
            return sb.ToString();
        }

        public static void PrintReceipt(Order order, BrandingSettings branding, string operatorName)
        {
            var receiptText = GenerateReceiptText(order, branding, operatorName);

            try
            {
                var printDoc = new PrintDocument();
                printDoc.PrintPage += (sender, e) =>
                {
                    using var font = new Font("Courier New", 9, System.Drawing.FontStyle.Regular);
                    var brush = System.Drawing.Brushes.Black;
                    var startX = 10.0f;
                    var startY = 10.0f;
                    var lineHeight = font.GetHeight(e.Graphics!);

                    var lines = receiptText.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
                    foreach (var line in lines)
                    {
                        e.Graphics!.DrawString(line, font, brush, startX, startY);
                        startY += lineHeight;
                    }
                };

                var printDialog = new System.Windows.Forms.PrintDialog
                {
                    Document = printDoc,
                    UseEXDialog = true
                };

                if (printDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    printDoc.Print();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not print receipt directly to hardware printer: {ex.Message}\n\nReceipt Text:\n\n{receiptText}",
                    "Thermal Receipt Preview", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
