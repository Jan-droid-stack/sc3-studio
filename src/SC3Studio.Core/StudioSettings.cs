namespace SC3Studio.Core;

// Volume is null until the app has seen or set the channel's volume. Added in settings version 2.
public sealed record ChannelSettings(
    string Name, bool Mute, FaderCurveOptions Curve, IReadOnlyList<string> ProcessNames, double? Volume = null);

public sealed record StudioSettings(
    int Version,
    IReadOnlyList<ChannelSettings> Channels,
    string? OutputDeviceId,
    string? InputDeviceId,
    int MeterRateHz)
{
    public const int CurrentVersion = 2;
    internal const int OldestVersion = 1;

    public string Theme { get; init; } = "Dark";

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
        {
            if (channel is null || string.IsNullOrWhiteSpace(channel.Name) || channel.Curve is null ||
                channel.ProcessNames is null || channel.ProcessNames.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("Each channel needs a name, curve and a list of non-blank process names.", nameof(Channels));
            if (channel.Volume is not (null or (>= 0 and <= 1)))
                throw new ArgumentException("Channel volume must be between 0 and 1.", nameof(Channels));
            _ = new FaderCurve(channel.Curve);
        }
    }
}
