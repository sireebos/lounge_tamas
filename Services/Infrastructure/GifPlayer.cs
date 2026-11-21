using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RestaurantManager.Services.Infrastructure
{
    public class GifPlayer
    {
        private readonly Image _targetImage;
        private readonly List<BitmapSource> _frames = new();
        private DispatcherTimer? _timer;
        private int _currentFrameIndex;

        public GifPlayer(Image targetImage)
        {
            _targetImage = targetImage ?? throw new ArgumentNullException(nameof(targetImage));
        }

        public bool LoadGif(string filePath, int frameDelayMs = 90)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    using var stream = File.OpenRead(filePath);
                    return LoadGifFromStream(stream, frameDelayMs);
                }

                // Check BaseDirectory candidates
                var candidate = Path.Combine(AppContext.BaseDirectory, filePath);
                if (File.Exists(candidate))
                {
                    using var stream = File.OpenRead(candidate);
                    return LoadGifFromStream(stream, frameDelayMs);
                }

                // Fallback to embedded WPF Pack URI
                var packUri = new Uri("pack://application:,,,/Resources/Tamas_splash.gif", UriKind.Absolute);
                var sri = System.Windows.Application.GetResourceStream(packUri);
                if (sri != null)
                {
                    using var s = sri.Stream;
                    return LoadGifFromStream(s, frameDelayMs);
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        public bool LoadGifFromStream(Stream stream, int frameDelayMs = 90)
        {
            try
            {
                var decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

                _frames.Clear();
                foreach (var frame in decoder.Frames)
                {
                    if (frame.CanFreeze) frame.Freeze();
                    _frames.Add(frame);
                }

                if (_frames.Count == 0) return false;

                _targetImage.Source = _frames[0];

                if (_frames.Count > 1)
                {
                    _timer?.Stop();
                    _timer = new DispatcherTimer(DispatcherPriority.Render)
                    {
                        Interval = TimeSpan.FromMilliseconds(frameDelayMs)
                    };
                    _timer.Tick += (s, e) =>
                    {
                        if (_frames.Count == 0) return;
                        _currentFrameIndex = (_currentFrameIndex + 1) % _frames.Count;
                        _targetImage.Source = _frames[_currentFrameIndex];
                    };
                    _timer.Start();
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Stop()
        {
            try
            {
                _timer?.Stop();
                _timer = null;
            }
            catch { }
        }
    }
}
