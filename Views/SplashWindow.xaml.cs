using System;
using System.IO;
using System.Windows;
using RestaurantManager.Services.Infrastructure;

namespace RestaurantManager.Views
{
    public partial class SplashWindow : Window
    {
        private GifPlayer? _gifPlayer;

        public SplashWindow()
        {
            InitializeComponent();
            LoadSplashGif();
            Loaded += SplashWindow_Loaded;
            Closing += SplashWindow_Closing;
        }

        private void SplashWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_gifPlayer == null)
            {
                LoadSplashGif();
            }
        }

        private void SplashWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _gifPlayer?.Stop();
        }

        private void LoadSplashGif()
        {
            try
            {
                _gifPlayer = new GifPlayer(SplashGifImage);

                string[] possiblePaths = new[]
                {
                    Path.Combine(AppContext.BaseDirectory, "Resources", "Tamas_splash.gif"),
                    Path.Combine(AppContext.BaseDirectory, "Tamas_splash.gif"),
                    @"C:\Users\Kb Computers\Documents\augment-projects\tamas_loungs\Resources\Tamas_splash.gif",
                    Path.Combine(Environment.CurrentDirectory, "Resources", "Tamas_splash.gif")
                };

                foreach (var path in possiblePaths)
                {
                    if (File.Exists(path) && _gifPlayer.LoadGif(path, 80))
                    {
                        break;
                    }
                }
            }
            catch { }
        }

        public void UpdateStatus(string message)
        {
            // No-op: Pure GIF splash screen with no text or window backdrop
        }
    }
}
