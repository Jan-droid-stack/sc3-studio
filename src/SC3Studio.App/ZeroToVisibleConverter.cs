using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SC3Studio.App;

/// <summary>Shows an element only while a count is zero (empty-list message).</summary>
public sealed class ZeroToVisibleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
