using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace RestaurantManager.Services.Infrastructure
{
    public class StringToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b)
                return b ? Visibility.Visible : Visibility.Collapsed;
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is Visibility v && v == Visibility.Visible;
        }
    }

    public class InverseBoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b)
                return b ? Visibility.Collapsed : Visibility.Visible;
            return Visibility.Visible;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value is Visibility v && v != Visibility.Visible;
        }
    }

    public class ActiveTabBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var isSelected = value is bool b && b;
            if (isSelected)
            {
                var brush = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1)
                };
                brush.GradientStops.Add(new GradientStop(Color.FromRgb(0xff, 0x57, 0x22), 0));
                brush.GradientStops.Add(new GradientStop(Color.FromRgb(0xe6, 0x4a, 0x19), 1));
                return brush;
            }
            return new SolidColorBrush(Color.FromRgb(0xfa, 0xf8, 0xf5));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class ActiveTabTextBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var isSelected = value is bool b && b;
            return isSelected ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8b));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class StockLevelBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int qty)
            {
                if (qty <= 0) return new SolidColorBrush(Color.FromRgb(0xef, 0x44, 0x44)); // Red
                if (qty <= 5) return new SolidColorBrush(Color.FromRgb(0xf5, 0x9e, 0x0b)); // Amber
                return new SolidColorBrush(Color.FromRgb(0x10, 0xb9, 0x81)); // Green
            }
            return new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8b));
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class StockLevelBadgeTextConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int qty)
            {
                if (qty <= 0) return "OUT OF STOCK";
                if (qty <= 5) return $"LOW STOCK ({qty})";
                return $"IN STOCK ({qty})";
            }
            return "UNKNOWN";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class CurrencyConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is decimal d)
            {
                return $"₦{d:N0}";
            }
            if (value is double dbl)
            {
                return $"₦{dbl:N0}";
            }
            return "₦0";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }

    public class PaymentMethodBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var str = (value as string ?? "").ToLower();
            return str switch
            {
                "cash" => new SolidColorBrush(Color.FromRgb(0x10, 0xb9, 0x81)),
                "transfer" => new SolidColorBrush(Color.FromRgb(0x63, 0x66, 0xf1)),
                "pos" or "card" => new SolidColorBrush(Color.FromRgb(0xf5, 0x9e, 0x0b)),
                _ => new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8b))
            };
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
