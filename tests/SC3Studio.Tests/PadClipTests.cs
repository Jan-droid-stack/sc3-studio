using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using NAudio.Wave;
using SC3Studio.Diagnostics;
using Xunit;

namespace SC3Studio.Tests;

public sealed class PadClipTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("sc3-clips-");

    [Theory]
    [InlineData("Pad A", true)]
    [InlineData("left PAD b", true)]
    [InlineData("keypad", true)]
    [InlineData("Fader 1", false)]
    [InlineData("", false)]
    public void FilterMatchesPadAnywhereIgnoringCase(string label, bool expected) =>
        Assert.Equal(expected, PadClip.MatchesLabel(label));

    [Fact]
    public void WavPreservesNativeFormatAndWritesOnlyFramesInsideSegment()
    {
        var format = new WaveFormatExtensible(1000, 32, 2, true, 32, 3);
        string path = Path.Combine(directory.FullName, "clip.wav");
        using var clip = new PadClip(path, 1.5) { EndMs = 4.5 };
        byte[] packet = Enumerable.Range(0, 48).Select(value => (byte)value).ToArray();

        Assert.True(clip.Write(format, packet, silent: false, packetStartMs: 0));
        clip.Finish(format);

        using var wav = new WaveFileReader(path);
        Assert.Equal(FormatBytes(format), FormatBytes(wav.WaveFormat));
        var data = new byte[24];
        wav.ReadExactly(data);
        Assert.Equal(packet[16..40], data);
        Assert.Equal(wav.Length, wav.Position);
    }

    [Fact]
    public void WavCapsDurationAndEncodesSilentUnsignedPcm()
    {
        var format = new WaveFormat(1000, 8, 1);
        string path = Path.Combine(directory.FullName, "clip.wav");
        using var clip = new PadClip(path, 0);

        Assert.True(clip.Write(format, new byte[11_000], silent: true, packetStartMs: 0));
        clip.Finish(format);

        using var wav = new WaveFileReader(path);
        Assert.Equal(TimeSpan.FromSeconds(10), wav.TotalTime);
        var data = new byte[10_000];
        wav.ReadExactly(data);
        Assert.All(data, sample => Assert.Equal(128, sample));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SessionSummarizesSegmentsAndArchivesOnlyOptedInPadAudio(bool saveClips)
    {
        var format = new WaveFormat(48_000, 16, 1);
        using var log = DiagnosticLog.Create(directory.FullName);
        log.StartCapture(saveClips);
        log.SetPadClipFormat(format);
        log.Label("Fader 1");
        log.Label("");
        long packetStart = (long)(Stopwatch.GetTimestamp() * (10_000_000.0 / Stopwatch.Frequency));
        log.Label("pAd A");
        log.Write(time => new AudioBlockEvent(time, "sc3", -80, [100, 200]));
        log.Write(time => new AudioBlockEvent(time, "sc3", -40, [419.8, 210.1]));
        log.Write(time => new AudioBlockEvent(time, "sc3", -30, [210.2, 420.1]));
        log.Write(time => new AudioBlockEvent(time, "sc3", -120, []));
        log.Label("");
        log.WritePadAudio(new byte[format.AverageBytesPerSecond], silent: false, packetStart);

        string zip = log.Finish(captured: true);

        using var archive = ZipFile.OpenRead(zip);
        var clips = archive.Entries.Where(entry => entry.Name.EndsWith(".wav", StringComparison.Ordinal));
        if (saveClips)
        {
            var entry = Assert.Single(clips);
            Assert.Equal("clip-2-pAd A.wav", entry.Name);
            string path = Path.Combine(Path.ChangeExtension(zip, null), entry.Name);
            using var wav = new WaveFileReader(path);
            Assert.True(wav.Length > 0);
        }
        else
        {
            Assert.Empty(clips);
        }

        Assert.Contains("Fader 1\t0\t-\t-\t0\t-", log.Summary, StringComparison.Ordinal);
        Assert.Contains("pAd A\t4\t-30.00\t-60.00\t2\t210/420 (2)", log.Summary, StringComparison.Ordinal);
    }

    private static byte[] FormatBytes(WaveFormat format)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        format.Serialize(writer);
        return buffer.ToArray();
    }

    public void Dispose() => directory.Delete(recursive: true);
}
