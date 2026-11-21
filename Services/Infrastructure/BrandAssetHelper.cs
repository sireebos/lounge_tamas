using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RestaurantManager.Services.Infrastructure
{
    public static class BrandAssetHelper
    {
        public static ImageSource? ResolveBrandImage(string? customPath, string fallbackAssetFileName)
        {
            try
            {
                // 1. If admin uploaded custom image and it exists on disk
                if (!string.IsNullOrEmpty(customPath) && File.Exists(customPath))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(customPath, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }

                // 2. Check installed client Resources directory
                var localResource = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", fallbackAssetFileName);
                if (File.Exists(localResource))
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.UriSource = new Uri(localResource, UriKind.Absolute);
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }

                // 3. Fallback to WPF pack URI embedded resource
                var packUri = new Uri($"pack://application:,,,/Resources/{fallbackAssetFileName}", UriKind.Absolute);
                var packBmp = new BitmapImage();
                packBmp.BeginInit();
                packBmp.UriSource = packUri;
                packBmp.CacheOption = BitmapCacheOption.OnLoad;
                packBmp.EndInit();
                packBmp.Freeze();
                return packBmp;
            }
            catch
            {
                return null;
            }
        }
    }
}
