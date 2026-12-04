using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using SC3Studio.Core;
using Xunit;

namespace SC3Studio.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("sc3-settings-");
    private string SettingsPath => Path.Combine(directory.FullName, "settings.json");

    [Fact]
    public void MissingFileReturnsDefaultsWithoutCreatingAFile()
    {
        var settings = new SettingsStore(NullLogger.Instance, SettingsPath).Load();

        Assert.Equal(StudioSettings.CurrentVersion, settings.Version);
        Assert.Equal(["Game", "Chat", "Music", "Browser"], settings.Channels.Select(channel => channel.Name));
        Assert.Equal(30, settings.MeterRateHz);
        Assert.Equal("Dark", settings.Theme);
        Assert.Null(settings.OutputDeviceId);
        Assert.Null(settings.InputDeviceId);
        Assert.Equal(["Gaming", "Discord", "Streaming", "Recording", "Music"], settings.Profiles.Select(profile => profile.Name));
        Assert.Equal("Gaming", settings.ActiveProfile);
        Assert.All(settings.Profiles, profile =>
        {
            Assert.True(profile.IsBuiltIn);
            Assert.Equal(settings.Channels, profile.Channels);
            Assert.Equal(settings.Master, profile.Master);
            Assert.Equal(settings.Mic, profile.Mic);
        });
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void SavesAndReplacesSettings()
    {
        var store = new SettingsStore(NullLogger.Instance, SettingsPath);
        store.Save(StudioSettings.CreateDefaults());
        var curve = new FaderCurveOptions(FaderCurveKind.Custom, 0.1, 0.9, 0.05, 0.1, 0.02, -40,
            [new(0, 0), new(0.5, 0.2), new(1, 1)]);
        store.Save(new(StudioSettings.CurrentVersion, [new("Voice", true, curve, ["discord", "teams"])],
            "render-id", "capture-id", 45) { Theme = "Paper" });

        var loaded = store.Load();
        Assert.Equal("render-id", loaded.OutputDeviceId);
        Assert.Equal("capture-id", loaded.InputDeviceId);
        Assert.Equal(45, loaded.MeterRateHz);
        Assert.Equal("Paper", loaded.Theme);
        var channel = Assert.Single(loaded.Channels);
        Assert.Equal("Voice", channel.Name);
        Assert.True(channel.Mute);
        Assert.Equal(["discord", "teams"], channel.ProcessNames);
        Assert.Equal(curve with { Points = null }, channel.Curve with { Points = null });
        Assert.Equal(curve.Points!, channel.Curve.Points!);
        Assert.Equal(SettingsPath, Assert.Single(Directory.GetFiles(directory.FullName)));
    }

    [Theory]
    [InlineData("{ broken json ")]
    [InlineData("""{"version":1,"meterRateHz":0}""")]
    public void CorruptFileIsPreservedAndLogged(string contents)
    {
        using var provider = new JsonFileLoggerProvider(directory.FullName);
        File.WriteAllText(SettingsPath, contents);
        var store = new SettingsStore(provider.CreateLogger(nameof(SettingsStore)), SettingsPath);

        Assert.Equal(4, store.Load().Channels.Count);
        string backup = Assert.Single(Directory.GetFiles(directory.FullName, "settings.corrupt-*.json"));
        Assert.False(File.Exists(SettingsPath));
        Assert.Equal(contents, File.ReadAllText(backup));
        using var log = JsonDocument.Parse(Assert.Single(File.ReadAllLines(Path.Combine(directory.FullName, "studio.jsonl"))));
        Assert.Equal("Warning", log.RootElement.GetProperty("level").GetString());
        Assert.Contains(backup, log.RootElement.GetProperty("message").GetString());
        store.Save(StudioSettings.CreateDefaults());
        Assert.Equal(contents, File.ReadAllText(backup));
    }

    [Fact]
    public void VersionOneFileLoadsWithUnknownVolumeAndIsUpgradedOnSave()
    {
        File.WriteAllText(SettingsPath, """{"version":1,"channels":[{"name":"Game","mute":false,"curve":{},"processNames":["game"]}],"meterRateHz":30}""");
        var store = new SettingsStore(NullLogger.Instance, SettingsPath);

        var loaded = store.Load();
        Assert.Equal(StudioSettings.CurrentVersion, loaded.Version);
        Assert.Equal("Dark", loaded.Theme);
        Assert.Null(Assert.Single(loaded.Channels).Volume);
        store.Save(loaded with { Channels = [loaded.Channels[0] with { Volume = 0.4 }] });
        Assert.Equal(0.4, store.Load().Channels[0].Volume);
        Assert.Empty(Directory.GetFiles(directory.FullName, "settings.corrupt-*.json"));
    }

    [Fact]
    public void VersionThreeZeroBaseLoadsAsNoneButVersionFourZeroIsARealLevel()
    {
        const string channel = "\"mode\":0,\"baseDb\":0";
        string body = "\"channels\":[{\"name\":\"Game\",\"mute\":false,\"curve\":{},\"processNames\":[],{C}}],\"master\":{\"name\":\"Master\",\"mute\":false,\"curve\":{},\"processNames\":[],{C}},\"meterRateHz\":30"
            .Replace("{C}", channel);
        var store = new SettingsStore(NullLogger.Instance, SettingsPath);

        File.WriteAllText(SettingsPath, "{\"version\":3," + body + "}");
        var old = store.Load();
        Assert.Null(old.Channels[0].BaseDb);
        Assert.Null(old.Master.BaseDb);
        Assert.Null(Assert.Single(old.Profiles).Master.BaseDb);

        File.WriteAllText(SettingsPath, "{\"version\":4," + body + "}");
        var current = store.Load();
        Assert.Equal(0, current.Channels[0].BaseDb);
        Assert.Equal(0, current.Master.BaseDb);
        var profile = Assert.Single(current.Profiles);
        Assert.Equal("Default", profile.Name);
        Assert.Equal(profile.Name, current.ActiveProfile);
        Assert.Equal(current.Channels, profile.Channels);
        Assert.Equal(current.Master, profile.Master);
        Assert.Equal(current.Mic, profile.Mic);
        store.Save(current);
        var reloaded = store.Load();
        Assert.Equal(0, reloaded.Master.BaseDb);
        Assert.Equal(0, Assert.Single(reloaded.Profiles).Master.BaseDb);
    }

    [Fact]
    public void VersionTwoFileDefaultsEveryChannelModeAndBaseDb()
    {
        File.WriteAllText(SettingsPath, """
            {"version":2,"channels":[
              {"name":"Game","mute":true,"curve":{},"processNames":["game"],"volume":0.4},
              {"name":"Chat","mute":false,"curve":{},"processNames":[]}
            ],"meterRateHz":30}
            """);
        var store = new SettingsStore(NullLogger.Instance, SettingsPath);

        var loaded = store.Load();
        Assert.Equal(StudioSettings.CurrentVersion, loaded.Version);
        Assert.All(loaded.Channels.Append(loaded.Master).Append(loaded.Mic), channel =>
        {
            Assert.Equal(ChannelMode.Default, channel.Mode);
            Assert.Null(channel.BaseDb);
        });
        Assert.Equal(0.4, loaded.Channels[0].Volume);
    }

    [Fact]
    public void FutureVersionIsPreservedAndLogged()
    {
        using var provider = new JsonFileLoggerProvider(directory.FullName);
        const string contents = """{"version":99,"newField":{"value":true}}""";
        File.WriteAllText(SettingsPath, contents);
        var store = new SettingsStore(provider.CreateLogger(nameof(SettingsStore)), SettingsPath);

        Assert.Equal(4, store.Load().Channels.Count);
        Assert.Throws<InvalidOperationException>(() => new SettingsStore(NullLogger.Instance, SettingsPath).Save(StudioSettings.CreateDefaults()));
        Assert.Equal(contents, File.ReadAllText(SettingsPath));
        Assert.Empty(Directory.GetFiles(directory.FullName, "settings.corrupt-*.json"));
        Assert.Contains("newer than supported", File.ReadAllText(Path.Combine(directory.FullName, "studio.jsonl")));
    }

    [Fact]
    public void LockedFileRemainsInPlaceUntilItCanBePreserved()
    {
        File.WriteAllText(SettingsPath, "corrupt");
        var store = new SettingsStore(NullLogger.Instance, SettingsPath);

        using (File.Open(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(4, store.Load().Channels.Count);

        Assert.Equal("corrupt", File.ReadAllText(SettingsPath));
        Assert.Equal(4, store.Load().Channels.Count);
        Assert.False(File.Exists(SettingsPath));
        Assert.Equal("corrupt", File.ReadAllText(Assert.Single(Directory.GetFiles(directory.FullName))));
    }

    [Fact]
    public void FailedPartialWriteKeepsOriginalAndRemovesTempFile()
    {
        var store = new SettingsStore(NullLogger.Instance, SettingsPath);
        var settings = StudioSettings.CreateDefaults();
        store.Save(settings);
        byte[] original = File.ReadAllBytes(SettingsPath);

        Assert.Throws<IOException>(() => store.Save(settings with { MeterRateHz = 60 }, temporary =>
        {
            temporary.Write("{\"version\":"u8);
            temporary.Flush();
            throw new IOException("Simulated interrupted write.");
        }));

        Assert.Equal(original, File.ReadAllBytes(SettingsPath));
        Assert.Equal(30, store.Load().MeterRateHz);
        Assert.Equal(SettingsPath, Assert.Single(Directory.GetFiles(directory.FullName)));
    }

    public void Dispose() => directory.Delete(recursive: true);
}
