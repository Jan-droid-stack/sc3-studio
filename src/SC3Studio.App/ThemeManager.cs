using System.Windows;

namespace SC3Studio.App;

/// <summary>Swaps the theme dictionary (merged dictionary 0) so every DynamicResource brush updates.</summary>
public static class ThemeManager
{
    public static void Apply(string name)
    {
        var merged = Application.Current.Resources.MergedDictionaries;
        merged[0] = new ResourceDictionary { Source = new Uri($"Themes/{name}.xaml", UriKind.Relative) };
    }
}
