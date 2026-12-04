namespace SC3Studio.Core;

public enum ChannelMode { Default, Custom }

// Volume is null until the app has seen or set the channel's volume. Added in settings version 2.
public sealed record ChannelSettings(
    string Name, bool Mute, FaderCurveOptions Curve, IReadOnlyList<string> ProcessNames, double? Volume = null)
{
    public ChannelMode Mode { get; init; } = ChannelMode.Default;
    // Null means no base level: the app leaves the factory level alone. 0 dB is a real level (the quietest on SC3 endpoints).
    public double? BaseDb { get; init; }
}

public sealed record ProfileSettings(string Name, IReadOnlyList<ChannelSettings> Channels,
    ChannelSettings Master, ChannelSettings Mic, bool IsBuiltIn = false);

public sealed record StudioSettings(
    int Version,
    IReadOnlyList<ChannelSettings> Channels,
    string? OutputDeviceId,
    string? InputDeviceId,
    int MeterRateHz)
{
    public const int CurrentVersion = 5;
    internal const int OldestVersion = 1;

    public string Theme { get; init; } = "Dark";
    public ChannelSettings Master { get; init; } = new("Master", false, new(), []);
    public ChannelSettings Mic { get; init; } = new("Mic", false, new(), []);
    public IReadOnlyList<ProfileSettings> Profiles { get; init; } = [];
    public string? ActiveProfile { get; init; }
    public bool IsProfileModified { get; init; }

    public static StudioSettings CreateDefaults()
    {
        var settings = new StudioSettings(CurrentVersion, [
            new("Game", false, new(), ["FortniteClient-Win64-Shipping"]),
            new("Chat", false, new(), ["Discord"]),
            new("Music", false, new(), ["Spotify"]),
            new("Browser", false, new(), ["chrome", "firefox", "msedge"])
        ], null, null, 30);
        string[] names = ["Gaming", "Discord", "Streaming", "Recording", "Music"];
        return settings with
        {
            Profiles = names.Select(name => settings.CaptureProfile(name) with { IsBuiltIn = true }).ToArray(),
            ActiveProfile = names[0]
        };
    }

    public ProfileSettings CaptureProfile(string name) => new(name, Channels.ToArray(), Master, Mic);

    internal StudioSettings WithLegacyProfile() => this with
    {
        Profiles = [CaptureProfile("Default")],
        ActiveProfile = "Default"
    };

    internal void Validate()
    {
        if (MeterRateHz <= 0)
            throw new ArgumentException("Meter rate must be positive.", nameof(MeterRateHz));
        if (Channels is null || Channels.Count == 0)
            throw new ArgumentException("Settings need at least one channel.", nameof(Channels));
        foreach (var channel in Channels)
            ValidateChannel(channel, endpoint: false);
        ValidateChannel(Master, endpoint: true);
        ValidateChannel(Mic, endpoint: true);
        if (Version < 5)
            return;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Profiles is null || Profiles.Count == 0)
            throw new ArgumentException("Settings need at least one profile.", nameof(Profiles));
        foreach (var profile in Profiles)
        {
            if (profile is null || string.IsNullOrWhiteSpace(profile.Name) || !names.Add(profile.Name) ||
                profile.Channels?.Count != Channels.Count)
                throw new ArgumentException("Profiles need unique names and matching channel counts.", nameof(Profiles));
            foreach (var channel in profile.Channels)
                ValidateChannel(channel, endpoint: false);
            ValidateChannel(profile.Master, endpoint: true);
            ValidateChannel(profile.Mic, endpoint: true);
        }
        if (ActiveProfile is null || !names.Contains(ActiveProfile))
            throw new ArgumentException("The active profile must refer to a saved profile.", nameof(ActiveProfile));
    }

    // Before version 4, a base of 0 meant "none".
    internal StudioSettings WithoutLegacyZeroBase()
    {
        static ChannelSettings Fix(ChannelSettings channel) => channel.BaseDb == 0 ? channel with { BaseDb = null } : channel;
        return this with { Channels = Channels.Select(Fix).ToArray(), Master = Fix(Master), Mic = Fix(Mic) };
    }

    private static void ValidateChannel(ChannelSettings channel, bool endpoint)
    {
        if (channel is null || string.IsNullOrWhiteSpace(channel.Name) || channel.Curve is null ||
            channel.ProcessNames is null || channel.ProcessNames.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Each channel needs a name, curve and a list of non-blank process names.", nameof(Channels));
        if (channel.Volume is not (null or (>= 0 and <= 1)))
            throw new ArgumentException("Channel volume must be between 0 and 1.", nameof(Channels));
        if (!Enum.IsDefined(channel.Mode))
            throw new ArgumentException("Unknown channel mode.", nameof(Channels));
        // The selected device supplies both limits for endpoint gain at runtime.
        if (channel.BaseDb is { } baseDb && (!double.IsFinite(baseDb) || (!endpoint && baseDb is not (>= -96 and <= 0))))
            throw new ArgumentException("Base dB is outside the channel range.", nameof(Channels));
        _ = new FaderCurve(channel.Curve);
    }
}
