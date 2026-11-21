using System;
using System.Windows;
using RestaurantManager.Models;

namespace RestaurantManager.Views
{
    public partial class AddWaiterDialog : Window
    {
        public Waiter? CreatedWaiter { get; private set; }

        public AddWaiterDialog()
        {
            InitializeComponent();
        }

        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            var code = CodeInput.Text.Trim();
            var name = NameInput.Text.Trim();
            var phone = PhoneInput.Text.Trim();

            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(name))
            {
                MessageBox.Show("Please enter both waiter code and name.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            CreatedWaiter = new Waiter
            {
                Code = code,
                Name = name,
                Phone = phone,
                IsActive = true,
                CreatedAt = DateTime.Now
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
