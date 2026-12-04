using System.Collections;
using System.ComponentModel;
using System.Windows.Input;
using SC3Studio.Audio;
using SC3Studio.Core;

namespace SC3Studio.App.ViewModels;

public sealed class ChannelViewModel : ObservableObject, INotifyDataErrorInfo
{
    private static readonly PropertyChangedEventArgs MeterChanged = new(nameof(MeterLevel));
    private static readonly PropertyChangedEventArgs PeakDbChanged = new(nameof(PeakDb));
    private static readonly PropertyChangedEventArgs PeakChanged = new(nameof(PeakHold));
    private static readonly DataErrorsChangedEventArgs PercentErrorsChanged = new(nameof(VolumePercent));
    private static readonly string[] PercentErrors = ["Enter a volume from 0 to 100."];
    private static readonly TimeSpan PeakDuration = TimeSpan.FromSeconds(1.5);

    private FaderCurve curve;
    private FaderCurveOptions curveOptions;
    private readonly bool endpoint;
    private readonly Action? soloChanged;
    private readonly Action<ChannelViewModel> modeChanged;
    private readonly Action<ChannelViewModel> baseDbChanged;
    private string name;
    private ChannelMode mode;
    private double? baseDb;
    private EndpointDbRange? endpointRange;
    private double endpointDb;
    private bool mute;
    private bool solo;
    private bool isSoloMuted;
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
        Action settingsChanged, Action<ChannelViewModel> modeChanged, Action<ChannelViewModel> baseDbChanged,
        Action observeSettingsChanged, Action? soloChanged = null, Action<ChannelViewModel, float>? writeEndpointDb = null)
    {
        name = settings.Name;
        mode = settings.Mode;
        baseDb = settings.BaseDb;
        endpoint = writeEndpointDb is not null;
        WriteEndpointDb = writeEndpointDb;
        this.modeChanged = modeChanged;
        this.baseDbChanged = baseDbChanged;
        mute = IsCustom && !endpoint && settings.Mute;
        assignedProcessNames = settings.ProcessNames;
        curveOptions = settings.Curve;
        curve = new(curveOptions);
        faderPosition = 1;
        volume = curve.ToVolume(faderPosition);
        if (IsCustom && !endpoint && settings.Volume is { } saved)
        {
            volume = curve.AdjustVolume(saved, 0);
            faderPosition = curve.ToPosition(volume);
            HasVolume = true;
        }
        WriteAudio = writeAudio;
        SettingsChanged = settingsChanged;
        ObserveSettingsChanged = observeSettingsChanged;
        this.soloChanged = soloChanged;
        FineUpCommand = new RelayCommand(_ => SetVolume(curve.AdjustVolume(volume, 1)));
        FineDownCommand = new RelayCommand(_ => SetVolume(curve.AdjustVolume(volume, -1)));
    }

    // False until a volume was saved, chosen by the user, or read from an app. Until then the app's own volume is never overwritten.
    internal bool HasVolume { get; private set; }

    private Action<ChannelViewModel, float?, bool?> WriteAudio { get; }
    private Action<ChannelViewModel, float>? WriteEndpointDb { get; }
    private Action SettingsChanged { get; }
    private Action ObserveSettingsChanged { get; }

    public string Name
    {
        get => name;
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && Set(ref name, value))
                SettingsChanged();
        }
    }

    public ChannelMode Mode
    {
        get => mode;
        set
        {
            if (!Enum.IsDefined(value) || !UpdateMode(value))
                return;
            modeChanged(this);
            SettingsChanged();
        }
    }

    private bool UpdateMode(ChannelMode value)
    {
        if (!Set(ref mode, value, nameof(Mode)))
            return false;
        if (!IsCustom)
            ResetTransientSettings();
        Notify(nameof(IsCustom));
        return true;
    }

    public bool IsCustom => Mode == ChannelMode.Custom;

    // Null means no base level (factory behaviour); any number in range, including 0, is a real level.
    public double? BaseDb
    {
        get => baseDb;
        set
        {
            if (value is { } db && ((endpoint && endpointRange is null) || !double.IsFinite(db) || db < MinDb || db > MaxDb))
            {
                Notify();
                return;
            }
            double? snapped = value is { } level && endpointRange is { } range ? range.Snap(level) : value;
            bool changed = Set(ref baseDb, snapped);
            if (!changed && snapped != value)
                Notify();
            if (changed || (snapped is { } applied && endpointRange is not null && endpointDb != applied))
                baseDbChanged(this);
            if (changed)
                SettingsChanged();
        }
    }

    public double MinDb => endpointRange?.MinDb ?? -96;
    public double MaxDb => endpointRange?.MaxDb ?? 0;

    // Default mode follows Windows. Edits to the live controls never change the mode.
    public bool Mute
    {
        get => mute;
        set
        {
            if (!IsCustom)
            {
                if (mute != value)
                    Notify();
            }
            else if (Set(ref mute, value))
            {
                WriteAudio(this, null, value);
                SettingsChanged();
            }
        }
    }

    public bool Solo
    {
        get => solo;
        set
        {
            if (IsCustom && soloChanged is not null && Set(ref solo, value))
                soloChanged();
        }
    }

    public bool IsSoloMuted => IsCustom && isSoloMuted;

    public double FaderPosition
    {
        get => faderPosition;
        set
        {
            if (!IsCustom)
            {
                if (value != faderPosition)
                    Notify();
                return;
            }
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
            if (!IsCustom)
            {
                if (value != VolumePercent)
                    Notify();
                return;
            }
            bool invalid = value is not (>= 0 and <= 100);
            UpdatePercentError(invalid);
            if (!invalid)
                SetVolume(curve.AdjustVolume(value / 100, 0));
        }
    }

    public ICommand FineUpCommand { get; }
    public ICommand FineDownCommand { get; }
    public double VolumeDb
    {
        get => endpoint ? endpointDb : ToDecibels(volume);
        set
        {
            if (!IsCustom || !double.IsFinite(value))
            {
                if (value != VolumeDb)
                    Notify();
                return;
            }
            if (endpoint)
            {
                if (endpointRange is not { } range)
                {
                    Notify();
                    return;
                }
                float snapped = range.Snap(value);
                if (Set(ref endpointDb, (double)snapped))
                {
                    WriteEndpointDb!(this, snapped);
                    SettingsChanged();
                }
                else if (value != snapped)
                    Notify();
            }
            else if (value <= -96)
                SetVolume(0);
            else
                SetVolume(curve.AdjustVolume(FromDecibels(Math.Min(value, MaxDb)), 0));
        }
    }
    public float MeterLevel => meterLevel;
    public double PeakDb => ToDecibels(meterLevel);
    public float PeakHold => peakHold;
    public IReadOnlyList<string> AssignedProcessNames => assignedProcessNames;
    public bool HasErrors => hasErrors;
    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
    public IEnumerable GetErrors(string? propertyName) =>
        hasErrors && (string.IsNullOrEmpty(propertyName) || propertyName == nameof(VolumePercent))
            ? PercentErrors : Array.Empty<string>();

    internal void UpdateAssignments(IReadOnlyList<string> names) =>
        Set(ref assignedProcessNames, names, nameof(AssignedProcessNames));

    internal void UpdateSoloMute(bool value) => Set(ref isSoloMuted, value, nameof(IsSoloMuted));

    private void ResetTransientSettings()
    {
        Set(ref solo, false, nameof(Solo));
        UpdateSoloMute(false);
        UpdatePercentError(false);
    }

    internal void ApplySettings(ChannelSettings settings)
    {
        curveOptions = settings.Curve;
        curve = new(curveOptions);
        Set(ref name, settings.Name, nameof(Name));
        UpdateMode(settings.Mode);
        ResetTransientSettings();
        Set(ref baseDb, settings.BaseDb, nameof(BaseDb));
        if (IsCustom)
            Set(ref mute, settings.Mute, nameof(Mute));

        if (IsCustom && settings.Volume is { } saved)
        {
            double level = curve.AdjustVolume(saved, 0);
            UpdateVolume(level, curve.ToPosition(level));
        }
        else
        {
            HasVolume = false;
            Set(ref faderPosition, curve.ToPosition(volume), nameof(FaderPosition));
        }
    }

    internal ChannelSettings CaptureSettings() => new(Name, Mute, curveOptions, AssignedProcessNames, HasVolume ? volume : null)
    {
        Mode = Mode,
        BaseDb = BaseDb
    };

    private void UpdatePercentError(bool invalid)
    {
        if (Set(ref hasErrors, invalid, nameof(HasErrors)))
            ErrorsChanged?.Invoke(this, PercentErrorsChanged);
    }

    private void SetVolume(double value) => SetLocalVolume(value, curve.ToPosition(value));

    private void SetLocalVolume(double value, double position)
    {
        if (IsCustom && UpdateVolume(value, position))
        {
            WriteAudio(this, (float)value, null);
            SettingsChanged();
        }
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
            if (!endpoint)
                Notify(nameof(VolumeDb));
        }
        return volumeChanged;
    }

    internal void ObserveVolume(float? level, bool? muted)
    {
        if (level is { } value && UpdateVolume(value, curve.ToPosition(value)) && !endpoint)
            ObserveSettingsChanged();
        if (muted is { } currentMute && Set(ref mute, currentMute, nameof(Mute)) && !endpoint)
            ObserveSettingsChanged();
    }

    internal void UpdateEndpointRange(EndpointDbRange? range)
    {
        if (endpointRange == range)
            return;
        endpointRange = range;
        Notify(nameof(MinDb));
        Notify(nameof(MaxDb));
    }

    internal void ObserveEndpointVolume(AudioVolume volume, float decibels)
    {
        Set(ref endpointDb, (double)decibels, nameof(VolumeDb));
        ObserveVolume(volume.Volume, volume.Muted);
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
        {
            Notify(MeterChanged);
            Notify(PeakDbChanged);
        }
        if (peakChanged)
            Notify(PeakChanged);
    }

    private static double ToDecibels(double scalar) => scalar > 0 ? 20 * Math.Log10(scalar) : -96;
    internal static double FromDecibels(double db) => db <= -96 ? 0 : Math.Pow(10, db / 20);
}
