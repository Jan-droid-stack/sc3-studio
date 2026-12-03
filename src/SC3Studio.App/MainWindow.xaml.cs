using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using SC3Studio.App.ViewModels;

namespace SC3Studio.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MixerViewModel old)
                old.PropertyChanged -= OnMixerChanged;
            if (e.NewValue is MixerViewModel mixer)
            {
                mixer.PropertyChanged += OnMixerChanged;
                ThemeManager.Apply(mixer.Theme);
            }
        };
    }

    private void OnMixerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MixerViewModel.Theme) && sender is MixerViewModel mixer)
            ThemeManager.Apply(mixer.Theme);
    }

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
