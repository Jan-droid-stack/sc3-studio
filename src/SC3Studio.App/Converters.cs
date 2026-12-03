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

/// <summary>Formats decibels with a true minus sign, for example "−12.0 dB" or "+6.0 dB"; silence (−96 dB or lower) shows "−∞ dB".</summary>
public sealed class DecibelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        double db when db <= -95.9 => "−∞ dB",
        double db => (db < -0.05 ? "−" : db > 0.05 ? "+" : "") + Math.Abs(db).ToString("0.0", CultureInfo.InvariantCulture) + " dB",
        _ => "",
    };

    // Accepts "−12", "-12.5 dB", "−∞". Anything else is a validation error on the binding.
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        TryParse(value as string, out double db) ? db : DependencyProperty.UnsetValue;

    internal static bool TryParse(string? text, out double db)
    {
        string t = (text ?? "").Replace("dB", "", StringComparison.OrdinalIgnoreCase).Replace('−', '-').Replace("+", "").Trim();
        if (t is "-∞" or "∞")
        {
            db = -96;
            return true;
        }
        return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out db) && double.IsFinite(db);
    }

}

/// <summary>Base level: null shows "Factory" (no base level); clearing the box or typing "factory" goes back to null.</summary>
public sealed class BaseDecibelConverter : IValueConverter
{
    private static readonly DecibelConverter Decibels = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double ? Decibels.Convert(value, targetType, parameter, culture) : "Factory";

    public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string text = (value as string ?? "").Trim();
        if (text.Length == 0 || text.Equals("factory", StringComparison.OrdinalIgnoreCase))
            return null;
        return DecibelConverter.TryParse(text, out double db) ? db : DependencyProperty.UnsetValue;
    }
}

/// <summary>Maps a channel mode to the mode switch: Custom is checked. Converts back to the bound enum by name.</summary>
public sealed class CustomModeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value?.ToString() == "Custom";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        targetType.IsEnum ? Enum.Parse(targetType, value is true ? "Custom" : "Default") : DependencyProperty.UnsetValue;
}
