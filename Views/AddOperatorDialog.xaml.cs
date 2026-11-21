using System;
using System.Windows;
using System.Windows.Controls;
using RestaurantManager.Models;

namespace RestaurantManager.Views
{
    public partial class AddOperatorDialog : Window
    {
        public User? CreatedUser { get; private set; }
        public string PlainPassword { get; private set; } = string.Empty;

        public AddOperatorDialog()
        {
            InitializeComponent();
        }

        private void SaveBtn_Click(object sender, RoutedEventArgs e)
        {
            var name = NameInput.Text.Trim();
            var email = EmailInput.Text.Trim();
            var password = PasswordInput.Text.Trim();
            var role = (RoleComboBox.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "cashier";

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("Please fill all fields.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            CreatedUser = new User
            {
                Name = name,
                Email = email,
                Role = role,
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            PlainPassword = password;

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
