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

    [Fact]
    public async Task DefaultFollowsWindowsAndIgnoresLiveEditsAndSolo()
    {
        var settings = SoloSettings();
        settings = settings with
        {
            Channels = [settings.Channels[0] with { Mode = ChannelMode.Default, Volume = 0.9, Mute = true }, settings.Channels[1]],
            Master = settings.Master with { Volume = 0.9, Mute = true },
            Mic = settings.Mic with { Volume = 0.9 }
        };
        await using var test = await MixerTest.StartAsync(settings, First);
        await test.Until(() => test.Channel.VolumePercent == 12.5 && test.Mixer.Master.VolumePercent == 50 &&
            test.Mixer.Mic.VolumePercent == 62.5);
        await test.AddAsync(OtherSession);
        test.Ui.Post(() =>
        {
            test.Channel.FaderPosition = 0.8;
            test.Channel.VolumePercent = 80;
            test.Channel.VolumeDb = -5;
            test.Channel.FineUpCommand.Execute(null);
            test.Channel.Mute = true;
            test.Channel.Solo = true;
            test.Channel.BaseDb = null;
            test.Mixer.Master.Mute = true;
            test.Mixer.Mic.VolumePercent = 30;
            test.Mixer.Mic.Mute = false;
            test.Mixer.Channels[1].Solo = true;
        });
        await test.AddAsync(Second);

        Assert.False(test.Channel.IsCustom);
        Assert.False(test.Channel.Solo);
        Assert.False(test.Channel.IsSoloMuted);
        Assert.Equal(new AudioVolume(0.125f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.Equal(new AudioVolume(0.125f, false), await test.Engine.GetSessionVolumeAsync(Second.Id));
        Assert.Equal(new AudioVolume(0.5f, false), await test.Engine.GetEndpointVolumeAsync(Speakers.Id));
        Assert.Equal(new AudioVolume(0.625f, true), await test.Engine.GetEndpointVolumeAsync(Mic.Id));

        await test.Engine.SetSessionVolumeAsync(First.Id, 0.5f);
        await test.Engine.SetSessionMuteAsync(First.Id, true);
        await test.Until(() => test.Channel.FaderPosition == 0.5 && test.Channel.Mute);
        Assert.Equal(20 * Math.Log10(0.5), test.Ui.Read(() => test.Channel.VolumeDb), 10);
        Assert.Equal(new AudioVolume(0.125f, false), await test.Engine.GetSessionVolumeAsync(Second.Id));
    }

    [Fact]
    public async Task DefaultBaseDbAppliesOnSetRestartAndNewSessionButFollowsExternalChanges()
    {
        await using var test = await MixerTest.StartAsync(Settings(processes: ["player"], mode: ChannelMode.Default), First);
        await test.Until(() => test.Channel.VolumePercent == 12.5);
        test.Ui.Post(() => test.Channel.BaseDb = 2);
        Assert.Null(test.Channel.BaseDb);
        Assert.Equal(0.125f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);

        test.Ui.Post(() => test.Channel.BaseDb = -10);
        float target = (float)Math.Pow(10, -10d / 20);
        Assert.Equal(new AudioVolume(target, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        await test.Until(() => Math.Abs(test.Channel.VolumeDb + 10) < 0.00001);
        await test.Engine.SetSessionVolumeAsync(First.Id, 0.5f);
        await test.Until(() => test.Channel.VolumePercent == 50);
        await test.AddAsync(Second);
        Assert.Equal(new AudioVolume(0.5f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.Equal(new AudioVolume(target, false), await test.Engine.GetSessionVolumeAsync(Second.Id));

        await test.AdvanceAsync(1000);
        await using var restarted = await MixerTest.StartAsync(test.Store.Load(), First);
        await restarted.Until(() => Math.Abs(restarted.Channel.VolumeDb + 10) < 0.00001);
        Assert.Equal(new AudioVolume(target, false), await restarted.Engine.GetSessionVolumeAsync(First.Id));
        restarted.Ui.Post(() => restarted.Channel.BaseDb = null);
        Assert.Equal(new AudioVolume(target, false), await restarted.Engine.GetSessionVolumeAsync(First.Id));
        await restarted.AddAsync(Second);
        Assert.Equal(new AudioVolume(0.125f, false), await restarted.Engine.GetSessionVolumeAsync(Second.Id));
    }

    [Fact]
    public async Task ModeChangesAdoptCurrentVolumeAndStopControlImmediately()
    {
        var settings = Settings(new(MinVolume: 0.2, MaxVolume: 0.8), ["player"], ChannelMode.Default);
        await using var test = await MixerTest.StartAsync(settings, First);
        await test.Until(() => test.Channel.VolumePercent == 12.5);
        test.Ui.Post(() =>
        {
            test.Channel.Mode = ChannelMode.Custom;
            Assert.True(test.Channel.IsCustom);
            Assert.Equal(12.5, test.Channel.VolumePercent);
            test.Channel.BaseDb = -10;
        });
        Assert.Equal(0.125f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);

        test.Ui.Post(() => test.Channel.VolumeDb = -6.020599913279624);
        Assert.Equal(0.5f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
        test.Ui.Post(() =>
        {
            test.Channel.Mode = ChannelMode.Default;
            test.Channel.VolumeDb = 0;
        });
        Assert.False(test.Channel.IsCustom);
        Assert.Equal(0.5f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
        await test.Engine.SetSessionVolumeAsync(First.Id, 0.75f);
        await test.Until(() => test.Channel.VolumePercent == 75);
    }

    [Fact]
    public async Task SessionDecibelInputClampsToCurveAndMinus96MeansSilence()
    {
        await using var test = await MixerTest.StartAsync(Settings(new(MinVolume: 0.25, MaxVolume: 0.75), ["player"]));
        await test.AddAsync(First);
        test.Ui.Post(() => test.Channel.VolumeDb = 5);
        Assert.Equal(0.75f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
        test.Ui.Post(() => test.Channel.VolumeDb = -50);
        Assert.Equal(0.25f, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
        test.Ui.Post(() => test.Channel.VolumeDb = -96);
        Assert.Equal(0, (await test.Engine.GetSessionVolumeAsync(First.Id))!.Value.Volume);
        Assert.Equal(-96, test.Ui.Read(() => test.Channel.VolumeDb));
    }

    [Fact]
    public async Task MicUsesSelectedCaptureEndpointAndRestoresMode()
    {
        await using var test = await MixerTest.StartAsync(Settings(mode: ChannelMode.Default));
        var mic = test.Mixer.Mic;
        await test.Until(() => mic.VolumePercent == 62.5 && mic.Mute);
        Assert.Equal([ChannelMode.Default, ChannelMode.Custom], test.Mixer.ChannelModes);
        test.Ui.Post(() =>
        {
            test.Channel.Mode = ChannelMode.Custom;
            test.Mixer.Master.Mode = ChannelMode.Custom;
            mic.Mode = ChannelMode.Custom;
            mic.Solo = true;
            mic.VolumePercent = 25;
            mic.Mute = false;
        });
        Assert.False(mic.Solo);
        Assert.False(mic.IsSoloMuted);
        Assert.Equal(new AudioVolume(0.25f, false), await test.Engine.GetEndpointVolumeAsync(Mic.Id));
        Assert.Equal(new AudioVolume(0.75f, false), await test.Engine.GetEndpointVolumeAsync(UsbMic.Id));
        test.Ui.Post(() => test.Mixer.SelectedInputDevice = UsbMic);
        await test.Until(() => mic.VolumePercent == 75);
        Assert.Equal(Mic.Id, Assert.Single(await test.Engine.GetDevicesAsync(), device => device.Flow == AudioFlow.Capture && device.IsDefault).Id);
        await test.AdvanceAsync(1000);
        await using var restarted = await MixerTest.StartAsync(test.Store.Load());
        Assert.True(restarted.Channel.IsCustom);
        Assert.True(restarted.Mixer.Master.IsCustom);
        Assert.True(restarted.Mixer.Mic.IsCustom);
    }

    [Fact]
    public async Task DefaultEndpointBaseDbAppliesOnStartupAndReconnect()
    {
        var settings = Settings() with { InputDeviceId = UsbMic.Id };
        settings = settings with { Mic = settings.Mic with { BaseDb = -10 } };
        await using var test = await MixerTest.StartAsync(settings);
        var mic = test.Mixer.Mic;
        await test.Until(() => Math.Abs(mic.VolumeDb + 10) < 0.00001);

        await test.Engine.SetEndpointVolumeAsync(UsbMic.Id, 0.5f);
        await test.Until(() => mic.VolumePercent == 50);
        await test.Engine.SimulateDefaultChangeAsync(AudioFlow.Capture, AudioRole.Communications, UsbMic.Id);
        await test.Until(() => test.Mixer.SelectedInputDevice?.DefaultRoles == AudioRole.Communications);
        Assert.Equal(0.5f, (await test.Engine.GetEndpointVolumeAsync(UsbMic.Id))!.Value.Volume);

        await test.Engine.SetDeviceStateAsync(UsbMic.Id, AudioDeviceState.Unplugged);
        await test.Until(() => test.Mixer.SelectedInputDevice?.Id == Mic.Id && mic.Mute);
        await test.Engine.SetDeviceStateAsync(UsbMic.Id, AudioDeviceState.Active);
        // The fallback can also show -10 dB. Only the USB mic reports unmuted.
        await test.Until(() => test.Mixer.SelectedInputDevice?.Id == UsbMic.Id && !mic.Mute &&
            Math.Abs(mic.VolumeDb + 10) < 0.00001);
        Assert.Equal(-10, (await test.Engine.GetEndpointVolumeStateAsync(UsbMic.Id))!.Value.Decibels, 5);
    }

    [Fact]
    public async Task ZeroDbIsARealBaseLevelOnEndpointsWhoseRangeStartsAtZero()
    {
        EndpointDbRange range = new(0, 16, 0.00390625f);
        await using var test = await MixerTest.StartAsync(dbRange: range);
        await test.Until(() => test.Mixer.Master.MaxDb == 16 && test.Mixer.Master.VolumeDb > 0);
        Assert.Null(test.Mixer.Master.BaseDb);

        test.Ui.Post(() => test.Mixer.Master.BaseDb = 0);

        Assert.Equal(0, (await test.Engine.GetEndpointVolumeStateAsync(Speakers.Id))!.Value.Decibels);
        Assert.Equal(0, test.Ui.Read(() => test.Mixer.Master.BaseDb));
        test.Ui.Post(() => test.Mixer.Master.BaseDb = null);
        await test.Engine.SetEndpointVolumeDbAsync(Speakers.Id, 12);
        await test.Until(() => test.Mixer.Master.VolumeDb == 12);
        Assert.Equal(12, (await test.Engine.GetEndpointVolumeStateAsync(Speakers.Id))!.Value.Decibels);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndpointDbControlsUseTheSelectedDevicesNativeRange(bool capture)
    {
        EndpointDbRange range = new(0, 16, 0.00390625f);
        await using var test = await MixerTest.StartAsync(dbRange: range);
        var channel = capture ? test.Mixer.Mic : test.Mixer.Master;
        var device = capture ? Mic : Speakers;
        await test.Until(() => channel.MaxDb == 16);
        Assert.Equal(0, channel.MinDb);
        Assert.Equal(range, (await test.Engine.GetEndpointVolumeStateAsync(device.Id))!.Value.Range);

        double initialDb = capture ? 10 : 8;
        test.Ui.Post(() =>
        {
            channel.VolumeDb = 6;
            channel.Mode = ChannelMode.Custom;
            Assert.Equal(initialDb, channel.VolumeDb);
        });
        Assert.Equal(initialDb, (await test.Engine.GetEndpointVolumeStateAsync(device.Id))!.Value.Decibels);

        test.Ui.Post(() => channel.VolumeDb = 6.001);
        Assert.Equal(6, (await test.Engine.GetEndpointVolumeStateAsync(device.Id))!.Value.Decibels);
        test.Ui.Post(() => channel.VolumeDb = 18);
        Assert.Equal(16, (await test.Engine.GetEndpointVolumeStateAsync(device.Id))!.Value.Decibels);

        test.Ui.Post(() =>
        {
            channel.Mode = ChannelMode.Default;
            channel.BaseDb = -1;
            Assert.Null(channel.BaseDb);
            Assert.Equal(16, channel.VolumeDb);
        });
        Assert.Equal(16, (await test.Engine.GetEndpointVolumeStateAsync(device.Id))!.Value.Decibels);
        test.Ui.Post(() =>
        {
            channel.BaseDb = 6.001;
            test.Channel.BaseDb = 6;
            Assert.Equal(6, channel.BaseDb);
            Assert.Null(test.Channel.BaseDb);
        });
        Assert.Equal(6, (await test.Engine.GetEndpointVolumeStateAsync(device.Id))!.Value.Decibels);
        await test.Engine.SetEndpointVolumeDbAsync(device.Id, 12);
        await test.Until(() => channel.VolumeDb == 12);
        Assert.Equal(6, channel.BaseDb);

        await test.AdvanceAsync(1000);
        await using var restarted = await MixerTest.StartAsync(test.Store.Load(), dbRange: range);
        var restartedChannel = capture ? restarted.Mixer.Mic : restarted.Mixer.Master;
        await restarted.Until(() => restartedChannel.VolumeDb == 6);
    }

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
        settings = settings with { Channels = [settings.Channels[0], new("Other", true, new(), []) { Mode = ChannelMode.Custom }] };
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
            master.Mode = ChannelMode.Custom;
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
    public async Task SwitchingProfilesAppliesAssignmentsAndKeepsDefaultVolumesAndMutes()
    {
        var settings = Settings(processes: ["other"], mode: ChannelMode.Default);
        var original = settings.CaptureProfile("Original");
        var curve = new FaderCurveOptions(MinVolume: 0.1, MaxVolume: 0.9);
        var follow = original with
        {
            Name = "Follow",
            Channels = [original.Channels[0] with { Name = "Player", Curve = curve, ProcessNames = ["PLAYER"], Volume = 0.75, Mute = true }],
            Master = original.Master with { Name = "Output", Volume = 0.75, Mute = true },
            Mic = original.Mic with { Name = "Input", Volume = 0.75, Mute = false }
        };
        var custom = follow with
        {
            Name = "Custom",
            Channels = [follow.Channels[0] with { Mode = ChannelMode.Custom }],
            Master = follow.Master with { Mode = ChannelMode.Custom },
            Mic = follow.Mic with { Mode = ChannelMode.Custom }
        };
        await using var test = await MixerTest.StartAsync(settings with
        {
            Profiles = [original, follow, custom], ActiveProfile = follow.Name
        }, First);
        await test.Until(() => test.Mixer.RunningApps.Count == 1 && test.Mixer.Master.VolumePercent == 50);
        Assert.Equal("Follow", test.Mixer.ActiveProfile);
        Assert.Equal("Original", test.Channel.Name);
        Assert.Null(test.Mixer.RunningApps[0].Channel);

        test.Ui.Post(() => test.Mixer.ActiveProfile = "Original");
        test.Ui.Post(() => test.Mixer.ActiveProfile = "Follow");
        await test.Until(() => test.Channel.VolumePercent == 12.5);
        Assert.Equal("Player", test.Channel.Name);
        Assert.Equal("Output", test.Mixer.Master.Name);
        Assert.Equal("Input", test.Mixer.Mic.Name);
        Assert.Same(test.Channel, test.Mixer.RunningApps[0].Channel);
        Assert.Equal(new FaderCurve(curve).ToPosition(0.125), test.Channel.FaderPosition);
        Assert.Equal(new AudioVolume(0.125f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.Equal(new AudioVolume(0.5f, false), await test.Engine.GetEndpointVolumeAsync(Speakers.Id));
        Assert.Equal(new AudioVolume(0.625f, true), await test.Engine.GetEndpointVolumeAsync(Mic.Id));
        Assert.False(test.Mixer.IsProfileModified);

        test.Ui.Post(() => test.Mixer.ActiveProfile = "Custom");
        Assert.True(test.Channel.IsCustom);
        Assert.Equal(new AudioVolume(0.75f, true), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.Equal(new AudioVolume(0.75f, true), await test.Engine.GetEndpointVolumeAsync(Speakers.Id));
        Assert.Equal(new AudioVolume(0.75f, false), await test.Engine.GetEndpointVolumeAsync(Mic.Id));
        Assert.False(test.Mixer.IsProfileModified);
    }

    [Fact]
    public async Task SwitchingProfilesAppliesExplicitDefaultBaseLevels()
    {
        var settings = Settings(processes: ["player"], mode: ChannelMode.Default);
        var original = settings.CaptureProfile("Original");
        var based = original with
        {
            Name = "Based",
            Channels = [original.Channels[0] with { BaseDb = -20 }],
            Master = original.Master with { BaseDb = -20 },
            Mic = original.Mic with { BaseDb = -20 }
        };
        await using var test = await MixerTest.StartAsync(settings with
        {
            Profiles = [original, based], ActiveProfile = original.Name
        }, First, new(-60, 0, 1));
        await test.Until(() => test.Channel.VolumePercent == 12.5);

        test.Ui.Post(() => test.Mixer.ActiveProfile = "Based");
        await test.Until(() => test.Mixer.Master.VolumeDb == -20 && test.Mixer.Mic.VolumeDb == -20);
        Assert.Equal(new AudioVolume(0.1f, false), await test.Engine.GetSessionVolumeAsync(First.Id));
        Assert.False(test.Mixer.IsProfileModified);
    }

    [Fact]
    public async Task ProfileCommandsProtectBuiltInsAndKeepEditsSeparateUntilSaved()
    {
        await using var test = await MixerTest.StartAsync(StudioSettings.CreateDefaults());
        var mixer = test.Mixer;
        var channel = test.Channel;
        test.Ui.Post(() =>
        {
            Assert.False(mixer.DeleteProfileCommand.CanExecute(null));
            Assert.False(mixer.RenameProfileCommand.CanExecute("Renamed"));
            Assert.False(mixer.SaveProfileAsCommand.CanExecute(" gaming "));
            Assert.False(mixer.SaveProfileAsCommand.CanExecute(" "));
            mixer.DeleteProfileCommand.Execute(null);
            mixer.RenameProfileCommand.Execute("Renamed");
            channel.Name = "Saved Gaming";
            Assert.True(mixer.IsProfileModified);
            mixer.SaveProfileCommand.Execute(null);
            Assert.False(mixer.IsProfileModified);
            channel.Name = "Custom Channel";
            mixer.SaveProfileAsCommand.Execute(" My Mix ");
            Assert.Equal("My Mix", mixer.ActiveProfile);
            Assert.False(mixer.IsProfileModified);
            mixer.AssignAppCommand.Execute(new AppAssignment("player", channel));
            mixer.Mic.Name = "Edited Mic";
            mixer.Theme = "Light";
            Assert.True(mixer.IsProfileModified);
            Assert.False(mixer.RenameProfileCommand.CanExecute("Discord"));
            mixer.RenameProfileCommand.Execute("My Renamed Mix");
            Assert.Equal("My Renamed Mix", mixer.ActiveProfile);
            Assert.True(mixer.IsProfileModified);
        });
        await test.AdvanceAsync(1000);
        var saved = test.Store.Load();
        Assert.True(saved.IsProfileModified);
        Assert.Equal("My Renamed Mix", saved.ActiveProfile);
        Assert.Equal("Edited Mic", saved.Mic.Name);
        Assert.Equal("Mic", saved.Profiles[^1].Mic.Name);
        Assert.Equal("Custom Channel", saved.Profiles[^1].Channels[0].Name);
        Assert.DoesNotContain("player", saved.Profiles[^1].Channels[0].ProcessNames);
        Assert.Equal("Saved Gaming", saved.Profiles[0].Channels[0].Name);

        test.Ui.Post(() =>
        {
            mixer.ActiveProfile = "Gaming";
            Assert.Equal("Saved Gaming", channel.Name);
            Assert.False(mixer.IsProfileModified);
            mixer.ActiveProfile = "My Renamed Mix";
            Assert.Equal("Custom Channel", channel.Name);
            Assert.Equal("Mic", mixer.Mic.Name);
            Assert.True(mixer.DeleteProfileCommand.CanExecute(null));
            mixer.DeleteProfileCommand.Execute(null);
            Assert.Equal("Gaming", mixer.ActiveProfile);
            Assert.Equal("Saved Gaming", channel.Name);
            Assert.Equal(["Gaming", "Discord", "Streaming", "Recording", "Music"], mixer.Profiles);
        });
        await test.AdvanceAsync(1000);
        Assert.Equal("Gaming", test.Store.Load().ActiveProfile);
        Assert.Equal(5, test.Store.Load().Profiles.Count);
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

    private static StudioSettings Settings(FaderCurveOptions? curve = null, IReadOnlyList<string>? processes = null,
        ChannelMode mode = ChannelMode.Custom) =>
        new(StudioSettings.CurrentVersion, [new("Original", false, curve ?? new(), processes ?? []) { Mode = mode }], null, null, 10);

    private static StudioSettings SoloSettings(double? otherVolume = null)
    {
        var settings = Settings(processes: ["player"]);
        return settings with
        {
            Channels = [settings.Channels[0], new("Other", false, new(), ["other"], otherVolume) { Mode = ChannelMode.Custom }]
        };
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

        internal static async Task<MixerTest> StartAsync(StudioSettings? settings = null, AudioSession? startupSession = null,
            EndpointDbRange? dbRange = null)
        {
            var test = new MixerTest(settings ?? Settings());
            try
            {
                await test.Engine.AddDeviceAsync(Speakers, new(0.5f, false), dbRange);
                await test.Engine.AddDeviceAsync(Headphones, new(0.75f, false));
                await test.Engine.AddDeviceAsync(Mic, new(0.625f, true), dbRange);
                await test.Engine.AddDeviceAsync(UsbMic, new(0.75f, false));
                if (startupSession is not null)
                    await test.Engine.AddSessionAsync(startupSession, new(0.125f, false));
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
