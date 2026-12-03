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

public sealed record StudioSettings(
    int Version,
    IReadOnlyList<ChannelSettings> Channels,
    string? OutputDeviceId,
    string? InputDeviceId,
    int MeterRateHz)
{
    public const int CurrentVersion = 4;
    internal const int OldestVersion = 1;

    public string Theme { get; init; } = "Dark";
    public ChannelSettings Master { get; init; } = new("Master", false, new(), []);
    public ChannelSettings Mic { get; init; } = new("Mic", false, new(), []);

    public static StudioSettings CreateDefaults() => new(CurrentVersion, [
        new("Game", false, new(), ["FortniteClient-Win64-Shipping"]),
        new("Chat", false, new(), ["Discord"]),
        new("Music", false, new(), ["Spotify"]),
        new("Browser", false, new(), ["chrome", "firefox", "msedge"])
    ], null, null, 30);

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
