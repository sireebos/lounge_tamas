using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using RestaurantManager.Models;

namespace RestaurantManager.Views
{
    public partial class AddInventoryItemDialog : Window
    {
        private readonly List<Category> _categories;
        private string? _selectedImagePath;
        public InventoryItem? CreatedItem { get; private set; }

        public AddInventoryItemDialog(List<Category> categories)
        {
            InitializeComponent();
            _categories = categories;

            CategoryComboBox.ItemsSource = _categories;
            if (_categories.Any())
            {
                CategoryComboBox.SelectedIndex = 0;
            }
        }

        private void BrowseImage_Click(object sender, RoutedEventArgs e)
        {
            var ofd = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select Product Image",
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|All Files (*.*)|*.*"
            };
            if (ofd.ShowDialog() == true)
            {
                try
                {
                    var baseDir = AppDomain.CurrentDomain.BaseDirectory;
                    var destDir = Path.Combine(baseDir, "Resources", "Products");
                    if (!Directory.Exists(destDir)) Directory.CreateDirectory(destDir);

                    var ext = Path.GetExtension(ofd.FileName);
                    var destFile = Path.Combine(destDir, $"prod_{Guid.NewGuid():N}{ext}");
                    File.Copy(ofd.FileName, destFile, true);
                    _selectedImagePath = destFile;

                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(destFile, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    ItemImagePreview.Source = bmp;
                    ItemImagePreview.Visibility = Visibility.Visible;
                    ItemImagePlaceholder.Visibility = Visibility.Collapsed;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to load image: {ex.Message}", "Image Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            var name = NameInput.Text.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Please enter an item name.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var sku = SkuInput.Text.Trim();
            int.TryParse(QuantityInput.Text.Trim(), out var qty);
            var unit = UnitInput.Text.Trim();
            decimal.TryParse(CostInput.Text.Trim(), out var cost);
            decimal.TryParse(SellInput.Text.Trim(), out var sell);
            int.TryParse(ThresholdInput.Text.Trim(), out var threshold);
            if (threshold <= 0) threshold = 5;

            var catId = CategoryComboBox.SelectedValue as int?;

            CreatedItem = new InventoryItem
            {
                Name = name,
                Sku = string.IsNullOrEmpty(sku) ? $"INV-{DateTime.Now:fff}" : sku,
                CategoryId = catId,
                Quantity = Math.Max(0, qty),
                Unit = string.IsNullOrEmpty(unit) ? "Plate" : unit,
                CostPrice = Math.Max(0, cost),
                SellingPrice = Math.Max(0, sell),
                LowStockThreshold = threshold,
                ImagePath = _selectedImagePath,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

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
