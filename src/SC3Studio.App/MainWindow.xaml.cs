using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using SC3Studio.App.ViewModels;

namespace SC3Studio.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyChrome();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MixerViewModel old)
                old.PropertyChanged -= OnMixerChanged;
            if (e.NewValue is MixerViewModel mixer)
            {
                mixer.PropertyChanged += OnMixerChanged;
                ApplyTheme(mixer.Theme);
            }
        };
    }

    private void OnMixerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MixerViewModel.Theme) && sender is MixerViewModel mixer)
            ApplyTheme(mixer.Theme);
    }

    private void ApplyTheme(string name)
    {
        ThemeManager.Apply(name);
        ApplyChrome();
    }

    // Title bar takes the plate colour so the window reads as one surface (Windows 11; ignored elsewhere).
    private void ApplyChrome()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || TryFindResource("BaseTopColor") is not Color plate || TryFindResource("TextBrush") is not SolidColorBrush text)
            return;
        int dark = plate.R + plate.G + plate.B < 384 ? 1 : 0;
        int caption = plate.R | plate.G << 8 | plate.B << 16;
        int captionText = text.Color.R | text.Color.G << 8 | text.Color.B << 16;
        DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(hwnd, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(hwnd, 36, ref captionText, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // Wheel on a fader is one fine step, never a jump.
    private void Fader_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ChannelViewModel channel && e.Delta != 0)
        {
            (e.Delta > 0 ? channel.FineUpCommand : channel.FineDownCommand).Execute(null);
            e.Handled = true;
        }
    }

    private void CommitOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            BindingOperations.GetBindingExpression((TextBox)sender, TextBox.TextProperty)?.UpdateSource();
    }

    private void AppChannel_Changed(object sender, SelectionChangedEventArgs e)
    {
        var box = (ComboBox)sender;
        if (box.DataContext is RunningApp app && box.SelectedItem is ChannelViewModel channel && channel != app.Channel &&
            DataContext is MixerViewModel mixer)
            mixer.AssignAppCommand.Execute(new AppAssignment(app.ProcessName, channel));
    }
}
