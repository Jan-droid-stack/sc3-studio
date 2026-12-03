using System.Collections;
using System.ComponentModel;
using System.Windows.Input;
using SC3Studio.Core;

namespace SC3Studio.App.ViewModels;

public sealed class ChannelViewModel : ObservableObject, INotifyDataErrorInfo
{
    private static readonly PropertyChangedEventArgs MeterChanged = new(nameof(MeterLevel));
    private static readonly PropertyChangedEventArgs PeakChanged = new(nameof(PeakHold));
    private static readonly DataErrorsChangedEventArgs PercentErrorsChanged = new(nameof(VolumePercent));
    private static readonly string[] PercentErrors = ["Enter a volume from 0 to 100."];
    private static readonly TimeSpan PeakDuration = TimeSpan.FromSeconds(1.5);

    private readonly FaderCurve curve;
    private readonly FaderCurveOptions curveOptions;
    private string name;
    private bool mute;
    private double faderPosition;
    private double volume;
    private bool hasErrors;
    private IReadOnlyList<string> assignedProcessNames;
    private float sample;
    private float meterLevel;
    private float peakHold;
    private TimeSpan lastMeterTime;
    private TimeSpan holdUntil;

    internal ChannelViewModel(ChannelSettings settings, Action<ChannelViewModel, float?, bool?> writeAudio,
        Action settingsChanged)
    {
        name = settings.Name;
        mute = settings.Mute;
        assignedProcessNames = settings.ProcessNames;
        curveOptions = settings.Curve;
        curve = new(curveOptions);
        faderPosition = 1;
        volume = curve.ToVolume(faderPosition);
        if (settings.Volume is { } saved)
        {
            volume = curve.AdjustVolume(saved, 0);
            faderPosition = curve.ToPosition(volume);
            HasVolume = true;
        }
        WriteAudio = writeAudio;
        SettingsChanged = settingsChanged;
        FineUpCommand = new RelayCommand(_ => SetVolume(curve.AdjustVolume(volume, 1)));
        FineDownCommand = new RelayCommand(_ => SetVolume(curve.AdjustVolume(volume, -1)));
    }

    // False until a volume was saved, chosen by the user, or read from an app. Until then the app's own volume is never overwritten.
    internal bool HasVolume { get; private set; }

    private Action<ChannelViewModel, float?, bool?> WriteAudio { get; }
    private Action SettingsChanged { get; }

    public string Name
    {
        get => name;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && Set(ref name, value))
                SettingsChanged();
        }
    }

    public bool Mute
    {
        get => mute;
        set
        {
            if (Set(ref mute, value))
            {
                WriteAudio(this, null, value);
                SettingsChanged();
            }
        }
    }

    public double FaderPosition
    {
        get => faderPosition;
        set
        {
            if (!double.IsFinite(value))
                return;
            double position = Math.Clamp(value, 0, 1);
            SetLocalVolume(curve.ToVolume(position), position);
        }
    }

    public double VolumePercent
    {
        get => volume * 100;
        set
        {
            bool invalid = value is not (>= 0 and <= 100);
            if (Set(ref hasErrors, invalid, nameof(HasErrors)))
                ErrorsChanged?.Invoke(this, PercentErrorsChanged);
            if (!invalid)
                SetVolume(curve.AdjustVolume(value / 100, 0));
        }
    }

    public ICommand FineUpCommand { get; }
    public ICommand FineDownCommand { get; }
    public float MeterLevel => meterLevel;
    public float PeakHold => peakHold;
    public IReadOnlyList<string> AssignedProcessNames => assignedProcessNames;
    public bool HasErrors => hasErrors;
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
    public IEnumerable GetErrors(string? propertyName) =>
        hasErrors && (string.IsNullOrEmpty(propertyName) || propertyName == nameof(VolumePercent))
            ? PercentErrors : Array.Empty<string>();

    internal void UpdateAssignments(IReadOnlyList<string> names) =>
        Set(ref assignedProcessNames, names, nameof(AssignedProcessNames));

    internal ChannelSettings CaptureSettings() => new(Name, Mute, curveOptions, AssignedProcessNames, HasVolume ? volume : null);

    private void SetVolume(double value) => SetLocalVolume(value, curve.ToPosition(value));

    private void SetLocalVolume(double value, double position)
    {
        if (UpdateVolume(value, position))
            WriteAudio(this, (float)value, null);
    }

    private bool UpdateVolume(double value, double position)
    {
        bool volumeChanged = volume != value || !HasVolume;
        volume = value;
        HasVolume = true;
        Set(ref faderPosition, position, nameof(FaderPosition));
        if (volumeChanged)
        {
            Notify(nameof(VolumePercent));
            SettingsChanged();
        }
        return volumeChanged;
    }

    internal void ObserveVolume(float? level, bool? muted)
    {
        if (level is { } value)
            UpdateVolume(value, curve.ToPosition(value));
        if (muted is { } currentMute && Set(ref mute, currentMute, nameof(Mute)))
            SettingsChanged();
    }

    internal void AccumulateMeter(float level) => sample = Math.Max(sample, level);

    internal void PublishMeter(TimeSpan now)
    {
        float level = sample;
        sample = 0;
        float peak = peakHold;
        if (level >= peak)
            holdUntil = now + PeakDuration;
        else if (now > holdUntil)
        {
            var fallStart = lastMeterTime > holdUntil ? lastMeterTime : holdUntil;
            peak = Math.Max(level, peak - (float)(now - fallStart).TotalSeconds);
        }
        lastMeterTime = now;
        SetMeter(level, Math.Max(level, peak));
    }

    internal void ResetMeter()
    {
        sample = 0;
        holdUntil = TimeSpan.Zero;
        lastMeterTime = TimeSpan.Zero;
        SetMeter(0, 0);
    }

    private void SetMeter(float level, float peak)
    {
        bool levelChanged = meterLevel != level;
        bool peakChanged = peakHold != peak;
        meterLevel = level;
        peakHold = peak;
        if (levelChanged)
            Notify(MeterChanged);
        if (peakChanged)
            Notify(PeakChanged);
    }
}
