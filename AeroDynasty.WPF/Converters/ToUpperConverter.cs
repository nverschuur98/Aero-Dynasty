using System;
using System.Globalization;
using System.Windows.Data;

namespace AeroDynasty.WPF.Converters
{
    /// <summary>
    /// Upper-cases a bound string for display (labels, button captions). One-way; keeps the source
    /// value untouched. Null passes through as null.
    /// </summary>
    public class ToUpperConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return (value as string)?.ToUpperInvariant();
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return value;
        }
    }
}
