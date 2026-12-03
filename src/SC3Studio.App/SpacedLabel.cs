using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace SC3Studio.App;

/// <summary>Uppercase, letter-spaced label. WPF has no letter-spacing, so hair spaces are inserted for display;
/// screen readers get the plain caption as the automation name.</summary>
public sealed class SpacedLabel : TextBlock
{
    public static readonly DependencyProperty CaptionProperty = DependencyProperty.Register(nameof(Caption), typeof(string),
        typeof(SpacedLabel), new PropertyMetadata("", (d, e) =>
        {
            var label = (SpacedLabel)d;
            string caption = (string?)e.NewValue ?? "";
            label.Text = string.Join('\u200A', caption.ToUpperInvariant().ToCharArray());
            AutomationProperties.SetName(label, caption);
        }));

    public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
}
