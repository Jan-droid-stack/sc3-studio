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

/// <summary>Formats decibels with a true minus sign, for example "−12.0 dB"; silence (−96 dB or lower) shows "−∞ dB".</summary>
public sealed class DecibelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        double db when db <= -95.9 => "−∞ dB",
        double db => (db < -0.05 ? "−" : "") + Math.Abs(db).ToString("0.0", CultureInfo.InvariantCulture) + " dB",
        _ => "",
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
