using System.Text.Json;
using SC3Studio.Diagnostics;
using Xunit;

namespace SC3Studio.Tests;

public sealed class DiagnosticDataTests
{
    [Fact]
    public void ByteDiffIncludesModifiedAddedAndRemovedIndexes()
    {
        Assert.Equal(new[] { 1, 3 }, DiagnosticData.ChangedIndexes([1, 2, 3], [1, 9, 3, 0]));
        Assert.Equal(new[] { 2 }, DiagnosticData.ChangedIndexes([1, 2, 3], [1, 2]));
        Assert.Empty(DiagnosticData.ChangedIndexes([1, 2], [1, 2]));
    }

    [Theory]
    [InlineData("AmpliGame sC3", true)]
    [InlineData("FiFiNe", true)]
    [InlineData("USB Audio Device", false)]
    [InlineData(null, false)]
    public void MatchesSc3AndFifineCaseInsensitively(string? name, bool expected) =>
        Assert.Equal(expected, DiagnosticData.MatchesName(name));

    [Theory]
    [InlineData("NotPresent", false, false)]
    [InlineData("Unplugged", false, false)]
    [InlineData("Unplugged", true, true)]
    [InlineData("Active", false, true)]
    public void StaleAudioEndpointsDoNotIdentifyUnpluggedHardware(string state, bool linked, bool expected) =>
        Assert.Equal(expected, DiagnosticData.AudioHasPresentHardware(state, linked));

    [Fact]
    public void EventJsonHasFlatTimestampAndTypeSpecificFields()
    {
        var time = new EventTime(new DateTimeOffset(2026, 12, 3, 18, 30, 0, TimeSpan.FromHours(1)), 4.125);
        using var hidJson = Json(new HidInputEvent(time, "hid-path", [12], 1, 2, "01AB", [1]));
        var hid = hidJson.RootElement;
        Assert.Equal("hid", hid.GetProperty("type").GetString());
        Assert.Equal("2026-12-03T18:30:00+01:00", hid.GetProperty("timestamp").GetString());
        Assert.Equal(4.125, hid.GetProperty("elapsedMs").GetDouble());
        Assert.Equal("hid-path", hid.GetProperty("interfacePath").GetString());
        Assert.Equal(12, hid.GetProperty("usagePages")[0].GetInt32());
        Assert.Equal(1, hid.GetProperty("reportId").GetInt32());
        Assert.Equal(2, hid.GetProperty("length").GetInt32());
        Assert.Equal("01AB", hid.GetProperty("hex").GetString());
        Assert.Equal(1, hid.GetProperty("changedIndexes")[0].GetInt32());
        Assert.False(hid.TryGetProperty("time", out _));

        using var audioJson = Json(new AudioBlockEvent(time, "capture-id", -30.5, [1047, 1568]));
        var audio = audioJson.RootElement;
        Assert.Equal("audio", audio.GetProperty("type").GetString());
        Assert.Equal("capture-id", audio.GetProperty("deviceId").GetString());
        Assert.Equal(-30.5, audio.GetProperty("rmsDbfs").GetDouble());
        Assert.Equal(1568, audio.GetProperty("peaksHz")[1].GetDouble());

        using var markerJson = Json(new MarkerEvent(time, "start", "Pad 1"));
        var marker = markerJson.RootElement;
        Assert.Equal("marker", marker.GetProperty("type").GetString());
        Assert.Equal("start", marker.GetProperty("action").GetString());
        Assert.Equal("Pad 1", marker.GetProperty("label").GetString());
    }

    [Fact]
    public void AudioAnalysisFindsBothTonesAndSuppressesSilence()
    {
        const int sampleRate = 48000;
        var analysis = new AudioAnalysis(sampleRate, 1);
        var samples = new float[sampleRate / 20];
        var silence = analysis.Analyze(samples);
        Assert.Equal(-120, silence.RmsDbfs);
        Assert.Empty(silence.PeaksHz);

        for (int i = 0; i < samples.Length; i++)
        {
            double time = (double)i / sampleRate;
            samples[i] = (float)(0.40 * Math.Sin(2 * Math.PI * 1047 * time) +
                0.25 * Math.Sin(2 * Math.PI * 1568 * time));
        }

        var result = analysis.Analyze(samples);
        Assert.InRange(result.RmsDbfs, -9.7, -9.3);
        Assert.Collection(result.PeaksHz,
            peak => Assert.InRange(peak, 1045, 1049),
            peak => Assert.InRange(peak, 1566, 1570));
    }

    private static JsonDocument Json(DiagnosticEvent item) =>
        JsonDocument.Parse(JsonSerializer.Serialize(item, item.GetType(), DiagnosticData.EventJson));
}
