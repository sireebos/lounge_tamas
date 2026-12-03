using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RestaurantManager.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        App.ApplyLogoIcon(this);
        Loaded += LoginWindow_Loaded;
    }

    private async void LoginWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var settings = await App.BrandingService!.GetSettingsAsync();
            Title = settings.WindowTitle;
            LogoText.Text = settings.LogoEmoji;
            
            var resolvedLogoPath = AdminSettingsView.ResolveImagePath(settings.LogoImagePath)
                ?? (File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "logo.png"))
                    ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "logo.png") : null);

            if (resolvedLogoPath != null)
            {
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(resolvedLogoPath, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    LogoImage.Source = bmp;
                    LogoImage.Visibility = Visibility.Visible;
                    LogoText.Visibility = Visibility.Collapsed;
                }
                catch { /* fall back to emoji logo */ }
            }

            // 2. Resolve and Load Login Hero Background Image (configurable in Admin Settings)
            string? heroPath = null;
            if (!string.IsNullOrEmpty(settings.SidebarBgImagePath))
            {
                heroPath = AdminSettingsView.ResolveImagePath(settings.SidebarBgImagePath);
            }

            if (string.IsNullOrEmpty(heroPath) || !File.Exists(heroPath))
            {
                var candidates = new[]
                {
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "lounge_hero.png"),
                    Path.Combine(AppContext.BaseDirectory, "Resources", "lounge_hero.png"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Resources", "lounge_hero.png"),
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lounge_hero.png")
                };
                heroPath = candidates.FirstOrDefault(File.Exists);
            }

            try
            {
                if (!string.IsNullOrEmpty(heroPath) && File.Exists(heroPath))
                {
                    var bmpHero = new BitmapImage();
                    bmpHero.BeginInit();
                    bmpHero.UriSource = new Uri(Path.GetFullPath(heroPath), UriKind.Absolute);
                    bmpHero.CacheOption = BitmapCacheOption.OnLoad;
                    bmpHero.EndInit();
                    LeftHeroImage.Source = bmpHero;
                }
                else
                {
                    // Fallback to embedded WPF pack resource
                    var packUri = new Uri("pack://application:,,,/Resources/lounge_hero.png", UriKind.Absolute);
                    LeftHeroImage.Source = new BitmapImage(packUri);
                }
                LeftHeroImage.Visibility = Visibility.Visible;

                var overlayHex = !string.IsNullOrWhiteSpace(settings.LoginHeroOverlayColor)
                    ? settings.LoginHeroOverlayColor
                    : "#85ff5722";

                if (overlayHex.Length == 7 && overlayHex.StartsWith("#"))
                    overlayHex = "#85" + overlayHex.Substring(1);

                try
                {
                    var topColor = (Color)ColorConverter.ConvertFromString(overlayHex);
                    var botAlpha = (byte)Math.Min(255, (int)(topColor.A * 1.38));
                    var botR = (byte)(topColor.R * 0.75);
                    var botG = (byte)(topColor.G * 0.25);
                    var botB = (byte)(topColor.B * 0.20);
                    LeftGradStop1.Color = topColor;
                    LeftGradStop2.Color = Color.FromArgb(botAlpha, botR, botG, botB);
                }
                catch
                {
                    LeftGradStop1.Color = (Color)ColorConverter.ConvertFromString("#85ff5722");
                    LeftGradStop2.Color = (Color)ColorConverter.ConvertFromString("#b8bf360c");
                }
            }
            catch
            {
                try
                {
                    LeftHeroImage.Source = new BitmapImage(new Uri("pack://application:,,,/Resources/lounge_hero.png", UriKind.Absolute));
                    LeftHeroImage.Visibility = Visibility.Visible;
                }
                catch { }
            }

            if (!string.IsNullOrWhiteSpace(settings.BusinessNameLine1))
                BrandLine1.Text = settings.BusinessNameLine1;
            if (!string.IsNullOrWhiteSpace(settings.BusinessNameLine2))
                BrandLine2.Text = settings.BusinessNameLine2;
            if (!string.IsNullOrWhiteSpace(settings.Tagline))
                TaglineText.Text = settings.Tagline;
            if (!string.IsNullOrWhiteSpace(settings.Description))
                DescriptionText.Text = settings.Description;
            if (!string.IsNullOrWhiteSpace(settings.CopyrightText))
                CopyrightText.Text = settings.CopyrightText;
            
            TrademarkFooterRight.Text = settings.TrademarkText;
            if (!string.IsNullOrWhiteSpace(settings.WelcomeTitle))
                WelcomeTitleText.Text = settings.WelcomeTitle;
            if (!string.IsNullOrWhiteSpace(settings.WelcomeSubtitle))
                WelcomeSubtitleText.Text = settings.WelcomeSubtitle;
            if (!string.IsNullOrWhiteSpace(settings.LoginButtonText))
                LoginButton.Content = settings.LoginButtonText;
            if (!string.IsNullOrWhiteSpace(settings.EmailLabel))
                EmailLabelText.Text = settings.EmailLabel;
            if (!string.IsNullOrWhiteSpace(settings.PasswordLabel))
                PasswordLabelText.Text = settings.PasswordLabel;
            if (!string.IsNullOrWhiteSpace(settings.QuickLoginTitle))
                QuickLoginLabel.Text = settings.QuickLoginTitle;
            if (!string.IsNullOrWhiteSpace(settings.PasswordHintText))
                DemoPasswordHint.Text = settings.PasswordHintText;
            // Load quick accounts only if explicitly enabled in Admin Settings (default: false / hidden)
            await LoadDemoAccounts(settings.ShowDemoLogin);
        }
        catch
        {
            // Fall back to clean XAML defaults (hidden by default)
            await LoadDemoAccounts(false);
        }
    }

    private async Task LoadDemoAccounts(bool showDemoLogin = false)
    {
        try
        {
            if (!showDemoLogin)
            {
                DemoAccountsSection.Visibility = Visibility.Collapsed;
                return;
            }

            var users = await App.UserService!.GetAllUsersAsync();
            DemoAccountsList.Children.Clear();

            if (users == null || users.Count == 0)
            {
                DemoAccountsSection.Visibility = Visibility.Collapsed;
                return;
            }

            string GetRoleEmoji(string? role) => role?.ToLower() switch
            {
                "developer" => "🔧",
                "admin" => "👤",
                "staff" => "👨‍🍳",
                "cashier" => "💰",
                _ => "👤"
            };

            foreach (var user in users.Where(u => u.Status == "active"))
            {
                var btn = new Button
                {
                    Tag = user.Email,
                    Style = (Style)FindResource("DemoAccountBtn")
                };
                btn.Click += DemoAccount_Click;

                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                sp.Children.Add(new TextBlock
                {
                    Text = GetRoleEmoji(user.Role),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });

                var displayName = (user.Name ?? user.Email ?? "User")
                    .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .FirstOrDefault() ?? "User";
                var txt = new TextBlock
                {
                    Text = displayName, // First name e.g. Admin, Developer, Cashier
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")),
                    VerticalAlignment = VerticalAlignment.Center
                };
                sp.Children.Add(txt);
                btn.Content = sp;

                DemoAccountsList.Children.Add(btn);
            }

            DemoAccountsSection.Visibility = DemoAccountsList.Children.Count > 0
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            App.Logger?.LogWarning(ex, "Failed to load demo accounts");
            DemoAccountsSection.Visibility = Visibility.Collapsed;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 0x2;

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Don't drag on double click
        if (e.ClickCount > 1) return;

        // Skip interactive elements so user can type, click buttons, and select chips
        if (IsInteractiveControl(e.OriginalSource as DependencyObject))
            return;

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try
            {
                var helper = new WindowInteropHelper(this);
                if (helper.Handle != IntPtr.Zero)
                {
                    ReleaseCapture();
                    SendMessage(helper.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                    return;
                }
            }
            catch { }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInteractiveControl(e.OriginalSource as DependencyObject))
            return;

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            try
            {
                var helper = new WindowInteropHelper(this);
                if (helper.Handle != IntPtr.Zero)
                {
                    ReleaseCapture();
                    SendMessage(helper.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                    return;
                }
            }
            catch { }

            try
            {
                DragMove();
            }
            catch (InvalidOperationException) { }
        }
    }

    private bool IsInteractiveControl(DependencyObject? element)
    {
        while (element != null && element != this)
        {
            if (element is System.Windows.Controls.Primitives.TextBoxBase ||
                element is PasswordBox ||
                element is System.Windows.Controls.Primitives.ButtonBase)
            {
                return true;
            }

            if (element is FrameworkElement fe)
            {
                if (fe.Cursor == Cursors.Hand || fe.Name == "CloseBtn" || fe.Tag?.ToString() == "Interactive")
                {
                    return true;
                }
            }

            element = VisualTreeHelper.GetParent(element);
        }
        return false;
    }

    private void CloseBtn_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void DemoAccount_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string email)
        {
            EmailBox.Text = email;
            PasswordBox.Password = email.Contains("dev") ? "@June41988" : "password";
            ErrorMessage.Text = "";
        }
    }

    private async void LoginBtn_Click(object sender, RoutedEventArgs e)
    {
        var email = EmailBox.Text;
        var password = PasswordBox.Password;

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            ErrorMessage.Text = "Please enter email and password";
            return;
        }

        try
        {
            LoginButton.IsEnabled = false;
            LoadingPanel.Visibility = Visibility.Visible;
            ErrorMessage.Text = "";

            var user = await App.UserService!.AuthenticateAsync(email, password);
            if (user != null)
            {
                App.CurrentUser = user;
                DialogResult = true;
                Close();
            }
            else
            {
                ErrorMessage.Text = "Invalid email or password";
                PasswordBox.Clear();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage.Text = $"Error: {ex.Message}";
        }
        finally
        {
            LoginButton.IsEnabled = true;
            LoadingPanel.Visibility = Visibility.Collapsed;
        }
    }
}
