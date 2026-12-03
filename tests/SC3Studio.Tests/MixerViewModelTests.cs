using Microsoft.Extensions.Logging.Abstractions;
using SC3Studio.App.ViewModels;
using SC3Studio.Audio;
using SC3Studio.Core;
using Xunit;

namespace SC3Studio.Tests;

public sealed class MixerViewModelTests
{
    private static readonly AudioDevice Speakers = new("speakers", "Speakers", AudioFlow.Render,
        AudioDeviceState.Active, AudioRole.Multimedia);
    private static readonly AudioDevice Headphones = new("headphones", "Headphones", AudioFlow.Render,
        AudioDeviceState.Active, AudioRole.None);
    private static readonly AudioDevice Mic = new("mic", "Microphone", AudioFlow.Capture,
        AudioDeviceState.Active, AudioRole.Console);
    private static readonly AudioDevice UsbMic = new("usb-mic", "USB microphone", AudioFlow.Capture,
        AudioDeviceState.Active, AudioRole.None);
    private static readonly AudioSession First = Session("first");
    private static readonly AudioSession Second = Session("second");
    private static readonly AudioSession OtherSession = Session("other") with { ProcessName = "other" };

    [Theory]
    [InlineData(FaderCurveKind.Linear, 0.5)]
    [InlineData(FaderCurveKind.Logarithmic, 0.03065343)]
    [InlineData(FaderCurveKind.Custom, 0.2)]
    public async Task FaderUsesTheConfiguredCurve(FaderCurveKind kind, double expected)
    {
        var curve = new FaderCurveOptions(Kind: kind,
            Points: kind == FaderCurveKind.Custom ? [new(0, 0), new(0.5, 0.2), new(1, 1)] : null);
        await using var test = await MixerTest.StartAsync(Settings(curve, ["player"]));
        await test.AddAsync(First);

        test.Ui.Post(() => test.Channel.FaderPosition = 0.5);

        Assert.Equal(expected, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume, 6);
        Assert.Equal(expected * 100, test.Ui.Read(() => test.Channel.VolumePercent), 5);
        Assert.Equal(0.5, test.Ui.Read(() => test.Channel.FaderPosition));
    }

    [Fact]
    public async Task UnknownChannelVolumeAdoptsTheAppsVolumeInsteadOfOverwritingIt()
    {
        await using var test = await MixerTest.StartAsync(Settings(processes: ["player"]));
        await test.AddAsync(First);
        await test.Until(() => test.Channel.VolumePercent == 12.5);

        Assert.Equal(new AudioVolume(0.125f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        test.Ui.Post(() => test.Channel.FaderPosition = 0.5);
        Assert.Equal(0.5f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
    }

    [Fact]
    public async Task SavedChannelVolumeIsAppliedToNewSessions()
    {
        var settings = Settings(processes: ["player"]);
        settings = settings with { Channels = [settings.Channels[0] with { Volume = 0.3 }] };
        await using var test = await MixerTest.StartAsync(settings);
        await test.AddAsync(First);

        Assert.Equal(0.3f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
    }

    [Fact]
    public async Task NumericInputValidatesAndFineCommandsStepInVolumeSpace()
    {
        var curve = new FaderCurveOptions(FaderCurveKind.Logarithmic, 0.1, 0.8, 0.1, 0.2, 0.03);
        await using var test = await MixerTest.StartAsync(Settings(curve, ["player"]));
        await test.AddAsync(First);

        test.Ui.Post(() =>
        {
            test.Channel.VolumePercent = 45;
            Assert.Equal(0.1 + 0.7 * (1 - Math.Log10(0.001 + 0.5 * 0.999) / -3),
                test.Channel.FaderPosition, 10);
            foreach (double invalid in new[] { -1d, 101d, double.NaN, double.PositiveInfinity })
            {
                test.Channel.VolumePercent = invalid;
                Assert.True(test.Channel.HasErrors);
                Assert.NotEmpty(test.Channel.GetErrors(nameof(ChannelViewModel.VolumePercent)).Cast<string>());
                Assert.Equal(45, test.Channel.VolumePercent, 10);
            }
            test.Channel.VolumePercent = 100;
            Assert.False(test.Channel.HasErrors);
            Assert.Equal(80, test.Channel.VolumePercent, 10);
            test.Channel.FineDownCommand.Execute(null);
            Assert.Equal(77, test.Channel.VolumePercent, 10);
        });
        Assert.Equal(0.77f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
        test.Ui.Post(() => test.Channel.FineUpCommand.Execute(null));
        Assert.Equal(0.8f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
    }

    [Fact]
    public async Task ExternalVolumeAndMuteFollowWithoutWritingBack()
    {
        var curve = new FaderCurveOptions(FaderCurveKind.Custom, 0.2, 0.9,
            Points: [new(0, 0), new(0.5, 0.2), new(1, 1)]);
        await using var test = await MixerTest.StartAsync(Settings(curve, ["player"]));
        await test.AddAsync(First);
        await test.AddAsync(Second);
        test.Ui.Post(() => test.Channel.FaderPosition = 0.75);
        var expectedOtherVolume = (float)new FaderCurve(curve).ToVolume(0.75);

        await test.Engine.SetSessionVolumeAsync(First.Id, 0.34f);
        await test.Until(() => Math.Abs(test.Channel.FaderPosition - 0.5) < 0.000001);
        await test.Engine.SetSessionMuteAsync(First.Id, true);
        await test.Until(() => test.Channel.Mute);
        await test.Engine.SetSessionVolumeAsync(First.Id, 0.1f);
        await test.Until(() => test.Channel.FaderPosition == 0);

        // An inverse-curve write back would clamp 0.1 to 0.2 and change the other session.
        Assert.Equal(new AudioVolume(0.1f, true), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.Equal(new AudioVolume(expectedOtherVolume, false), await test.Engine.GetSessionVolumeAsync(Second.Id));
    }

    [Fact]
    public async Task SoloMutesOtherChannelsAndAllowsMultipleSoloedChannels()
    {
        await using var test = await MixerTest.StartAsync(SoloSettings());
        var other = test.Mixer.Channels[1];
        await test.AddAsync(First);
        await test.AddAsync(OtherSession);

        test.Ui.Post(() => test.Channel.Solo = true);
        Assert.False(test.Ui.Read(() => test.Channel.IsSoloMuted));
        Assert.True(test.Ui.Read(() => other.IsSoloMuted));
        Assert.False(test.Ui.Read(() => other.Mute));
        Assert.False((await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Muted);
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);

        test.Ui.Post(() => other.Solo = true);
        Assert.False(test.Ui.Read(() => other.IsSoloMuted));
        Assert.False((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);

        test.Ui.Post(() => test.Channel.Solo = false);
        Assert.True((await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Muted);
        test.Ui.Post(() => other.Solo = false);
        Assert.False(test.Ui.Read(() => test.Channel.IsSoloMuted));
        Assert.False((await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Muted);
        Assert.False((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
    }

    [Fact]
    public async Task SoloPreservesTheChannelsOwnMuteThroughUnsoloAndRestart()
    {
        await using var test = await MixerTest.StartAsync(SoloSettings());
        var other = test.Mixer.Channels[1];
        await test.AddAsync(OtherSession);

        test.Ui.Post(() =>
        {
            other.Mute = true;
            test.Channel.Solo = true;
            other.Solo = true;
        });
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
        test.Ui.Post(() => other.Solo = false);
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
        test.Ui.Post(() => test.Channel.Solo = false);
        Assert.True(test.Ui.Read(() => other.Mute));
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);

        test.Ui.Post(() =>
        {
            test.Channel.Solo = true;
            test.Mixer.Dispose();
        });
        await using var restarted = await MixerTest.StartAsync(test.Store.Load());
        Assert.All(restarted.Mixer.Channels, channel => Assert.False(channel.Solo));
        Assert.True(restarted.Mixer.Channels[1].Mute);
    }

    [Theory]
    [InlineData(null, 0.125)]
    [InlineData(0.5, 0.5)]
    public async Task SessionsAppearingDuringSoloGetTheEffectiveMute(double? savedVolume, double expectedVolume)
    {
        await using var test = await MixerTest.StartAsync(SoloSettings(savedVolume));
        var other = test.Mixer.Channels[1];
        test.Ui.Post(() => test.Channel.Solo = true);
        await test.AddAsync(OtherSession);
        await test.Until(() => other.VolumePercent == expectedVolume * 100);

        Assert.Equal(new AudioVolume((float)expectedVolume, true), await test.Engine.GetSessionVolumeAsync(OtherSession.Id));
        Assert.False(test.Ui.Read(() => other.Mute));
        test.Ui.Post(() => test.Channel.Solo = false);
        Assert.Equal(new AudioVolume((float)expectedVolume, false), await test.Engine.GetSessionVolumeAsync(OtherSession.Id));
    }

    [Fact]
    public async Task ExternalMuteChangesUpdateTheChannelDuringSolo()
    {
        await using var test = await MixerTest.StartAsync(SoloSettings());
        var other = test.Mixer.Channels[1];
        await test.AddAsync(OtherSession);
        test.Ui.Post(() =>
        {
            other.Mute = true;
            test.Channel.Solo = true;
        });

        await test.Engine.SetSessionMuteAsync(OtherSession.Id, false);
        await test.Until(() => !other.Mute);
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);

        test.Ui.Post(() => test.Channel.Solo = false);
        Assert.False((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
    }

    [Fact]
    public async Task MasterHasNoSoloEffect()
    {
        await using var test = await MixerTest.StartAsync(SoloSettings());
        await test.AddAsync(First);
        await test.AddAsync(OtherSession);

        test.Ui.Post(() => test.Mixer.Master.Solo = true);
        Assert.False(test.Ui.Read(() => test.Mixer.Master.Solo));
        Assert.False(test.Ui.Read(() => test.Mixer.Master.IsSoloMuted));
        Assert.All(test.Mixer.Channels, channel => Assert.False(test.Ui.Read(() => channel.IsSoloMuted)));
        Assert.False((await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Muted);
        Assert.False((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
    }

    [Fact]
    public async Task UnassignAndDisposeReleaseSoloMute()
    {
        await using var test = await MixerTest.StartAsync(SoloSettings());
        var other = test.Mixer.Channels[1];
        await test.AddAsync(OtherSession);
        test.Ui.Post(() => test.Channel.Solo = true);
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
        test.Ui.Post(() => test.Mixer.UnassignAppCommand.Execute("other"));
        Assert.False((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);

        test.Ui.Post(() => test.Mixer.AssignAppCommand.Execute(new AppAssignment("other", other)));
        Assert.True((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
        test.Ui.Post(test.Mixer.Dispose);
        Assert.False((await test.Engine.GetSessionVolumeAsync(OtherSession.Id))!.Value.Muted);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0.5, -6.020599913279624)]
    [InlineData(0, -96)]
    public async Task VolumeAndMeterExposeDecibelsWithTheirScalarNotifications(double scalar, double expected)
    {
        await using var test = await MixerTest.StartAsync(Settings(processes: ["player"]));
        await test.AddAsync(First);
        await test.Until(() => test.Channel.VolumePercent == 12.5);
        await test.Engine.SetPeakAsync(First.Id, 0.25f);
        await test.AdvanceAsync(100);

        var changes = new List<string?>();
        test.Ui.Post(() =>
        {
            test.Channel.PropertyChanged += (_, change) => changes.Add(change.PropertyName);
            test.Channel.VolumePercent = scalar * 100;
            Assert.Equal(expected, test.Channel.VolumeDb, 10);
            Assert.Contains(nameof(ChannelViewModel.VolumePercent), changes);
            Assert.Contains(nameof(ChannelViewModel.VolumeDb), changes);
        });

        await test.Engine.SetPeakAsync(First.Id, (float)scalar);
        await test.AdvanceAsync(99);
        Assert.DoesNotContain(nameof(ChannelViewModel.PeakDb), test.Ui.Read(changes.ToArray));
        await test.AdvanceAsync(1);
        test.Ui.Post(() =>
        {
            Assert.Equal(expected, test.Channel.PeakDb, 10);
            Assert.Contains(nameof(ChannelViewModel.MeterLevel), changes);
            Assert.Contains(nameof(ChannelViewModel.PeakDb), changes);
        });
    }

    [Fact]
    public async Task AssignmentAppliesToCurrentAndFutureSessionsAndUnassignStopsControl()
    {
        await using var test = await MixerTest.StartAsync();
        await test.AddAsync(First);
        test.Ui.Post(() =>
        {
            Assert.Null(Assert.Single(test.Mixer.RunningApps).Channel);
            test.Channel.VolumePercent = 38;
            test.Channel.Mute = true;
            test.Mixer.AssignAppCommand.Execute(new AppAssignment("PLAYER", test.Channel));
            Assert.Same(test.Channel, Assert.Single(test.Mixer.RunningApps).Channel);
            Assert.Equal("PLAYER", Assert.Single(test.Channel.AssignedProcessNames));
        });
        Assert.Equal(new AudioVolume(0.38f, true), await test.Engine.GetSessionVolumeAsync(First.Id));
        await test.AddAsync(Second);
        Assert.Equal(new AudioVolume(0.38f, true), await test.Engine.GetSessionVolumeAsync(Second.Id));
        test.Ui.Post(() =>
        {
            test.Channel.Mute = false;
            test.Channel.FaderPosition = 0.6;
        });
        Assert.Equal(new AudioVolume(0.6f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.Equal(new AudioVolume(0.6f, false), await test.Engine.GetSessionVolumeAsync(Second.Id));

        test.Ui.Post(() =>
        {
            test.Mixer.UnassignAppCommand.Execute("player");
            test.Channel.FaderPosition = 0.25;
            test.Channel.Mute = true;
            Assert.Null(Assert.Single(test.Mixer.RunningApps).Channel);
            Assert.Empty(test.Channel.AssignedProcessNames);
        });
        Assert.Equal(new AudioVolume(0.6f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        await test.Engine.ExpireSessionAsync(First.Id);
        await test.Engine.DisconnectSessionAsync(Second.Id);
        await test.Until(() => test.Mixer.RunningApps.Count == 0);
    }

    [Fact]
    public async Task MovingAnAssignmentGivesOnlyTheNewChannelControl()
    {
        var settings = Settings(processes: ["player"]);
        settings = settings with { Channels = [settings.Channels[0], new("Other", true, new(), [])] };
        await using var test = await MixerTest.StartAsync(settings);
        await test.AddAsync(First);
        test.Ui.Post(() =>
        {
            var other = test.Mixer.Channels[1];
            other.VolumePercent = 65;
            test.Mixer.AssignAppCommand.Execute(new AppAssignment("PLAYER", other));
            test.Channel.VolumePercent = 50;
            Assert.Empty(test.Channel.AssignedProcessNames);
            Assert.Same(other, Assert.Single(test.Mixer.RunningApps).Channel);
        });
        Assert.Equal(new AudioVolume(0.65f, true), await test.Engine.GetSessionVolumeAsync(First.Id));
    }

    [Fact]
    public async Task MasterReadsAndWritesTheSelectedEndpoint()
    {
        await using var test = await MixerTest.StartAsync();
        var master = test.Mixer.Master;
        await test.Until(() => master.VolumePercent == 50);
        test.Ui.Post(() =>
        {
            master.VolumePercent = 25;
            master.Mute = true;
        });
        Assert.Equal(new AudioVolume(0.25f, true), await test.Engine.GetEndpointVolumeAsync(Speakers.Id));
        Assert.Equal(new AudioVolume(0.75f, false), await test.Engine.GetEndpointVolumeAsync(Headphones.Id));
        await test.Engine.SetEndpointVolumeAsync(Speakers.Id, 0.125f);
        await test.Engine.SetEndpointMuteAsync(Speakers.Id, false);
        await test.Until(() => master.FaderPosition == 0.125 && !master.Mute);
    }

    [Fact]
    public async Task MissingDevicesFallBackAndReconnectBySavedId()
    {
        await using var test = await MixerTest.StartAsync(Settings() with
        {
            OutputDeviceId = Headphones.Id,
            InputDeviceId = UsbMic.Id
        });
        Assert.Equal(Headphones, test.Ui.Read(() => test.Mixer.SelectedOutputDevice));
        Assert.Equal(UsbMic, test.Ui.Read(() => test.Mixer.SelectedInputDevice));

        await test.Engine.RemoveDeviceAsync(Headphones.Id);
        await test.Engine.SetDeviceStateAsync(UsbMic.Id, AudioDeviceState.Unplugged);
        await test.Until(() => test.Mixer.SelectedOutputDevice == Speakers && test.Mixer.SelectedInputDevice == Mic &&
            test.Mixer.Master.VolumePercent == 50);

        await test.Engine.RemoveDeviceAsync(Speakers.Id);
        await test.Until(() => test.Mixer.SelectedOutputDevice is null && test.Mixer.Master.MeterLevel == 0);
        await test.Engine.AddDeviceAsync(Headphones, new(0.625f, true));
        await test.Engine.SetDeviceStateAsync(UsbMic.Id, AudioDeviceState.Active);
        await test.Until(() => test.Mixer.SelectedOutputDevice == Headphones && test.Mixer.SelectedInputDevice == UsbMic &&
            test.Mixer.Master.VolumePercent == 62.5 && test.Mixer.Master.Mute);
    }

    [Fact]
    public async Task MissingPreferenceAtStartupTracksDefaultUntilThePreferredDeviceAppears()
    {
        await using var test = await MixerTest.StartAsync(Settings() with { OutputDeviceId = "preferred-output" });
        Assert.Equal(Speakers, test.Ui.Read(() => test.Mixer.SelectedOutputDevice));

        await test.Engine.SimulateDefaultChangeAsync(AudioFlow.Render, AudioRole.Multimedia, Headphones.Id);
        await test.Until(() => test.Mixer.SelectedOutputDevice?.Id == Headphones.Id);
        var preferred = Headphones with { Id = "preferred-output" };
        await test.Engine.AddDeviceAsync(preferred);
        await test.Until(() => test.Mixer.SelectedOutputDevice == preferred);
        var devices = await test.Engine.GetDevicesAsync();
        Assert.Equal(Headphones.Id, Assert.Single(devices, device => device.Flow == AudioFlow.Render && device.IsDefault).Id);
    }

    [Fact]
    public async Task EngineFaultIsLoggedAndLaterDeviceAndSessionEventsStillWork()
    {
        await using var test = await MixerTest.StartAsync();
        test.Engine.DevicesChanged += Fail;
        await test.Engine.SimulateDefaultChangeAsync(AudioFlow.Render, AudioRole.Multimedia, Headphones.Id);
        test.Engine.DevicesChanged -= Fail;

        await test.Until(() => test.Mixer.SelectedOutputDevice?.Id == Headphones.Id);
        Assert.Contains("Synthetic audio fault", File.ReadAllText(test.LogPath));
        await test.AddAsync(First with { Id = new(Headphones.Id, "after-fault") });

        static void Fail(object? sender, AudioDeviceChange change) => throw new InvalidOperationException("Synthetic audio fault");
    }

    [Fact]
    public async Task MetersUseLoudestSessionAndHoldPeaksBeforeFalling()
    {
        await using var test = await MixerTest.StartAsync(Settings(processes: ["player"]));
        await test.AddAsync(First);
        await test.AddAsync(Second);
        await test.Engine.SetPeakAsync(Speakers.Id, 0.625f);
        await test.Engine.SetPeakAsync(First.Id, 0.25f);
        await test.Engine.SetPeakAsync(Second.Id, 0.75f);
        await test.AdvanceAsync(100);
        Assert.Equal((0.75f, 0.75f), test.Ui.Read(() => (test.Channel.MeterLevel, test.Channel.PeakHold)));
        Assert.Equal((0.625f, 0.625f),
            test.Ui.Read(() => (test.Mixer.Master.MeterLevel, test.Mixer.Master.PeakHold)));

        await test.Engine.SetPeakAsync(Speakers.Id, 0);
        await test.Engine.SetPeakAsync(Second.Id, 0);
        await test.AdvanceAsync(1500);
        Assert.Equal((0.25f, 0.75f), test.Ui.Read(() => (test.Channel.MeterLevel, test.Channel.PeakHold)));
        Assert.Equal(0.625f, test.Ui.Read(() => test.Mixer.Master.PeakHold));
        await test.AdvanceAsync(250);
        Assert.Equal(0.5f, test.Ui.Read(() => test.Channel.PeakHold));
        Assert.Equal(0.375f, test.Ui.Read(() => test.Mixer.Master.PeakHold));
        await test.AdvanceAsync(1000);
        Assert.Equal(0.25f, test.Ui.Read(() => test.Channel.PeakHold));
        Assert.Equal(0, test.Ui.Read(() => test.Mixer.Master.PeakHold));
    }

    [Fact]
    public async Task SettingsDebounceAndFlushOnExitAndRestorePreferredSelections()
    {
        var options = new FaderCurveOptions(FaderCurveKind.Logarithmic, FineStep: 0.02);
        await using var test = await MixerTest.StartAsync(Settings(options));
        test.Ui.Post(() => test.Channel.Name = "Edited");
        await test.AdvanceAsync(750);
        test.Ui.Post(() =>
        {
            test.Channel.Mute = true;
            test.Mixer.SelectedOutputDevice = Headphones;
            test.Mixer.SelectedInputDevice = UsbMic;
            test.Mixer.AssignAppCommand.Execute(new AppAssignment("player", test.Channel));
        });
        await test.AdvanceAsync(999);
        Assert.Equal("Original", test.Store.Load().Channels[0].Name);
        await test.AdvanceAsync(1);
        var saved = test.Store.Load();
        Assert.Equal("Edited", saved.Channels[0].Name);
        Assert.Equal(options, saved.Channels[0].Curve);
        Assert.True(saved.Channels[0].Mute);
        Assert.Equal(["player"], saved.Channels[0].ProcessNames);
        Assert.Equal(Headphones.Id, saved.OutputDeviceId);
        Assert.Equal(UsbMic.Id, saved.InputDeviceId);

        test.Ui.Post(() =>
        {
            test.Channel.Name = "Flushed";
            test.Mixer.Dispose();
        });
        await using var restarted = await MixerTest.StartAsync(test.Store.Load());
        Assert.Equal("Flushed", restarted.Channel.Name);
        Assert.True(restarted.Channel.Mute);
        Assert.Equal("player", Assert.Single(restarted.Channel.AssignedProcessNames));
        Assert.Equal(Headphones, restarted.Ui.Read(() => restarted.Mixer.SelectedOutputDevice));
        Assert.Equal(UsbMic, restarted.Ui.Read(() => restarted.Mixer.SelectedInputDevice));
    }

    [Fact]
    public async Task ThemeChangeNotifiesAndSavesAfterDebounce()
    {
        await using var test = await MixerTest.StartAsync();
        Assert.Equal(["Dark", "Light", "Graphite", "Paper"], test.Mixer.ThemeNames);
        int themeChanges = 0;
        test.Mixer.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(MixerViewModel.Theme))
                themeChanges++;
        };
        test.Ui.Post(() => test.Mixer.Theme = "Graphite");

        Assert.Equal(1, themeChanges);
        await test.AdvanceAsync(999);
        Assert.Equal("Dark", test.Store.Load().Theme);
        await test.AdvanceAsync(1);
        await using var restarted = await MixerTest.StartAsync(test.Store.Load());
        Assert.Equal("Graphite", restarted.Mixer.Theme);
    }

    [Fact]
    public async Task UnknownSavedThemeFallsBackToDarkAndLogsWarning()
    {
        await using var test = await MixerTest.StartAsync(Settings() with { Theme = "UnknownTheme" });

        Assert.Equal("Dark", test.Mixer.Theme);
        Assert.Contains("Unknown saved theme UnknownTheme", File.ReadAllText(test.LogPath));
    }

    private static AudioSession Session(string id) =>
        new(new(Speakers.Id, id), 42, "player", "Media player", null, AudioSessionState.Active, false);

    private static StudioSettings Settings(FaderCurveOptions? curve = null, IReadOnlyList<string>? processes = null) =>
        new(StudioSettings.CurrentVersion, [new("Original", false, curve ?? new(), processes ?? [])], null, null, 10);

    private static StudioSettings SoloSettings(double? otherVolume = null)
    {
        var settings = Settings(processes: ["player"]);
        return settings with { Channels = [settings.Channels[0], new("Other", false, new(), ["other"], otherVolume)] };
    }

    private sealed class MixerTest : IAsyncDisposable
    {
        private readonly string directory = Directory.CreateTempSubdirectory("sc3-mixer-").FullName;
        private readonly ManualClock clock = new();
        private readonly JsonFileLoggerProvider logs;
        internal ImmediateDispatcher Ui { get; } = new();
        internal FakeAudioEngine Engine { get; }
        internal SettingsStore Store { get; }
        internal MixerViewModel Mixer { get; }
        internal ChannelViewModel Channel => Mixer.Channels[0];
        internal string LogPath => Path.Combine(directory, "studio.jsonl");

        private MixerTest(StudioSettings settings)
        {
            Store = new SettingsStore(NullLogger.Instance, Path.Combine(directory, "settings.json"));
            Store.Save(settings);
            logs = new JsonFileLoggerProvider(directory);
            Engine = new FakeAudioEngine(TimeSpan.FromMilliseconds(100), clock);
            Mixer = new MixerViewModel(Engine, Store, Store.Load(), Ui, logs.CreateLogger(nameof(MixerViewModel)), clock);
        }

        internal static async Task<MixerTest> StartAsync(StudioSettings? settings = null)
        {
            var test = new MixerTest(settings ?? Settings());
            try
            {
                await test.Engine.AddDeviceAsync(Speakers, new(0.5f, false));
                await test.Engine.AddDeviceAsync(Headphones, new(0.75f, false));
                await test.Engine.AddDeviceAsync(Mic);
                await test.Engine.AddDeviceAsync(UsbMic);
                await test.Ui.Read(test.Mixer.InitializeAsync);
                await test.Until(() => test.Mixer.OutputDevices.Count == 2 && test.Mixer.InputDevices.Count == 2 &&
                    test.Mixer.SelectedInputDevice is not null);
                return test;
            }
            catch
            {
                await test.DisposeAsync();
                throw;
            }
        }

        internal async Task AddAsync(AudioSession session)
        {
            await Engine.AddSessionAsync(session, new(0.125f, false));
            await Until(() => Mixer.RunningApps.Any(app => app.Group.Sessions.Any(s => s.Id == session.Id)));
        }

        internal async Task Until(Func<bool> condition)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!Ui.Read(condition))
                await Task.Delay(10, timeout.Token);
        }

        internal async Task AdvanceAsync(int milliseconds)
        {
            Ui.Post(() => clock.Advance(TimeSpan.FromMilliseconds(milliseconds)));
            // An engine read completes after the queued meter sample and its immediate UI callback.
            await Engine.GetDevicesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            Ui.Post(Mixer.Dispose);
            await Engine.DisposeAsync();
            logs.Dispose();
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class ImmediateDispatcher : IUiDispatcher
    {
        private readonly Lock gate = new();

        public void Post(Action action)
        {
            lock (gate)
                action();
        }

        internal T Read<T>(Func<T> read)
        {
            lock (gate)
                return read();
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        private readonly List<ManualTimer> timers = [];
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            timer.Change(dueTime, period);
            timers.Add(timer);
            return timer;
        }

        internal void Advance(TimeSpan by)
        {
            ticks += by.Ticks;
            foreach (var timer in timers)
                timer.FireIfDue();
        }

        private sealed class ManualTimer(ManualClock clock, TimerCallback callback, object? state) : ITimer
        {
            private long? due;
            private TimeSpan period;

            public bool Change(TimeSpan dueTime, TimeSpan repeat)
            {
                due = dueTime == Timeout.InfiniteTimeSpan ? null : clock.ticks + dueTime.Ticks;
                period = repeat;
                return true;
            }

            internal void FireIfDue()
            {
                if (due is { } time && time <= clock.ticks)
                {
                    Change(period, period);
                    callback(state);
                }
            }

            public void Dispose() => due = null;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
