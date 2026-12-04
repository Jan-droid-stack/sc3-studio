using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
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
                UpdateProfileKeys();
            }
        };
    }

    private void OnMixerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MixerViewModel.Theme) && sender is MixerViewModel mixer)
            ApplyTheme(mixer.Theme);
        else if (e.PropertyName is nameof(MixerViewModel.ActiveProfile) or nameof(MixerViewModel.Profiles))
            UpdateProfileKeys();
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

    // Base level (Default mode). Steps start from the current level when no base is set ("Factory"),
    // stay inside the strip's dB range, and grow until the view model's snapping actually moves the value.
    private void BaseStep(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        StepBase(button.DataContext, double.Parse((string)button.CommandParameter, System.Globalization.CultureInfo.InvariantCulture));
    }

    private void BaseBox_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta != 0)
        {
            StepBase(((FrameworkElement)sender).DataContext, e.Delta > 0 ? 0.5 : -0.5);
            e.Handled = true;
        }
    }

    private void BaseReset(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ChannelViewModel channel)
            channel.BaseDb = null;
    }

    private static void StepBase(object? context, double step)
    {
        if (context is not ChannelViewModel channel)
            return;
        double start = channel.BaseDb ?? channel.VolumeDb;
        for (int i = 1; i <= 8; i++)
        {
            channel.BaseDb = Math.Clamp(start + step * i, channel.MinDb, channel.MaxDb);
            if (channel.BaseDb is { } now && Math.Abs(now - start) > 1e-6)
                return;
        }
    }

    // ---- Profiles. Switching replaces unsaved edits, so a modified profile asks Save, Discard or Cancel first. ----

    private enum Prompt { Switch, SaveAs, Rename, Delete }

    private Prompt prompt;
    private string? pendingProfile;

    // Rename and Delete follow the view model's own rules (built-in profiles cannot be renamed or deleted).
    private void UpdateProfileKeys()
    {
        if (DataContext is not MixerViewModel mixer)
            return;
        DeleteKey.IsEnabled = mixer.DeleteProfileCommand.CanExecute(null);
        RenameKey.IsEnabled = mixer.RenameProfileCommand.CanExecute(mixer.ActiveProfile);
    }

    // The picker only requests a switch; the selection is put back until the switch really happens.
    private void Profile_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MixerViewModel mixer && ProfileBox.SelectedItem is string name && name != mixer.ActiveProfile)
            Dispatcher.BeginInvoke(() =>
            {
                ProfileBox.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedItemProperty)?.UpdateTarget();
                RequestProfile(name);
            });
    }

    private void ProfileStep(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MixerViewModel mixer || mixer.Profiles.Count == 0)
            return;
        var names = mixer.Profiles;
        int step = int.Parse((string)((Button)sender).CommandParameter, System.Globalization.CultureInfo.InvariantCulture);
        int index = names.ToList().IndexOf(mixer.ActiveProfile);
        RequestProfile(names[((index + step) % names.Count + names.Count) % names.Count]);
    }

    private void RequestProfile(string name)
    {
        if (DataContext is not MixerViewModel mixer || name == mixer.ActiveProfile)
            return;
        if (!mixer.IsProfileModified)
        {
            mixer.ActiveProfile = name;
            return;
        }
        pendingProfile = name;
        PromptText.Text = $"{mixer.ActiveProfile} has unsaved changes. Switching to {name} discards them.";
        ShowPrompt(Prompt.Switch, "SAVE", "Save changes and switch", "DISCARD", PromptPrimary);
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e) => ShowName(Prompt.SaveAs, "");

    private void Rename_Click(object sender, RoutedEventArgs e) =>
        ShowName(Prompt.Rename, ((MixerViewModel)DataContext).ActiveProfile);

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        PromptText.Text = $"Delete the profile {((MixerViewModel)DataContext).ActiveProfile}? This cannot be undone.";
        ShowPrompt(Prompt.Delete, "DELETE", "Delete profile", null, PromptCancel);
    }

    private void ShowName(Prompt kind, string text)
    {
        PromptText.Text = "";
        NameBox.Text = text;
        ShowPrompt(kind, kind == Prompt.SaveAs ? "SAVE" : "RENAME", kind == Prompt.SaveAs ? "Save as new profile" : "Rename profile", null, NameBox);
        NameBox.SelectAll();
    }

    private void ShowPrompt(Prompt kind, string primary, string primaryName, string? secondary, IInputElement focus)
    {
        prompt = kind;
        bool naming = kind is Prompt.SaveAs or Prompt.Rename;
        NameBox.Visibility = naming ? Visibility.Visible : Visibility.Collapsed;
        PromptText.Visibility = naming ? Visibility.Collapsed : Visibility.Visible;
        PromptPrimary.Content = primary;
        AutomationProperties.SetName(PromptPrimary, primaryName);
        PromptSecondary.Visibility = secondary is null ? Visibility.Collapsed : Visibility.Visible;
        PromptBar.Visibility = Visibility.Visible;
        NameBox_TextChanged(NameBox, null!);
        Dispatcher.BeginInvoke(() => focus.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void HidePrompt()
    {
        PromptBar.Visibility = Visibility.Collapsed;
        ProfileBox.Focus();
    }

    private bool NameIsValid(MixerViewModel mixer) =>
        prompt == Prompt.SaveAs ? mixer.SaveProfileAsCommand.CanExecute(NameBox.Text)
        : mixer.RenameProfileCommand.CanExecute(NameBox.Text);

    private void NameBox_TextChanged(object sender, TextChangedEventArgs? e)
    {
        if (DataContext is MixerViewModel mixer && prompt is Prompt.SaveAs or Prompt.Rename)
            PromptPrimary.IsEnabled = NameIsValid(mixer);
        else
            PromptPrimary.IsEnabled = true;
    }

    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && PromptPrimary.IsEnabled)
        {
            PromptPrimary_Click(sender, e);
            e.Handled = true;
        }
    }

    private void Prompt_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            HidePrompt();
            e.Handled = true;
        }
    }

    private void PromptPrimary_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MixerViewModel mixer)
            return;
        switch (prompt)
        {
            case Prompt.Switch when pendingProfile is { } name:
                mixer.SaveProfileCommand.Execute(null);
                mixer.ActiveProfile = name;
                break;
            case Prompt.SaveAs when NameIsValid(mixer):
                mixer.SaveProfileAsCommand.Execute(NameBox.Text);
                break;
            case Prompt.Rename when NameIsValid(mixer):
                mixer.RenameProfileCommand.Execute(NameBox.Text);
                break;
            case Prompt.Delete:
                mixer.DeleteProfileCommand.Execute(null);
                break;
            default:
                return;
        }
        pendingProfile = null;
        HidePrompt();
    }

    // Discard: only used by the switch prompt.
    private void PromptSecondary_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MixerViewModel mixer && pendingProfile is { } name)
            mixer.ActiveProfile = name;
        pendingProfile = null;
        HidePrompt();
    }

    // Cancel keeps the current profile and its unsaved changes.
    private void PromptCancel_Click(object sender, RoutedEventArgs e)
    {
        pendingProfile = null;
        HidePrompt();
    }

    private void AppChannel_Changed(object sender, SelectionChangedEventArgs e)
    {
        var box = (ComboBox)sender;
        if (box.DataContext is RunningApp app && box.SelectedItem is ChannelViewModel channel && channel != app.Channel &&
            DataContext is MixerViewModel mixer)
            mixer.AssignAppCommand.Execute(new AppAssignment(app.ProcessName, channel));
    }
}
