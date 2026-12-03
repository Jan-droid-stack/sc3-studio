using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using NAudio.Wave;

namespace SC3Studio.Diagnostics;

internal sealed class DiagnosticLog : IDisposable
{
    private const double SegmentNoiseThresholdDbfs = -80;
    private static readonly JsonSerializerOptions InventoryJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly object gate = new();
    private readonly StreamWriter events;
    private StreamWriter? errors;
    private long clock;
    private DateTimeOffset wallTime;
    private string? label;
    private bool savePadClips;
    private WaveFormat? padClipFormat;
    private readonly Queue<PadClip> padClips = new();
    private PadClip? currentClip;
    private TaskCompletionSource? padClipsDrained;
    private readonly List<AudioBlockEvent> segmentBlocks = [];
    private readonly StringBuilder segmentRows = new();
    private bool finished;
    private int hidOpened;
    private int audioOpened;
    private int errorCount;
    private long hidReports;
    private long audioBlocks;
    private long markers;

    private DiagnosticLog(string folder, StreamWriter events)
    {
        Folder = folder;
        this.events = events;
    }

    private string Folder { get; }
    public string Summary { get; private set; } = "";

    public static DiagnosticLog Create(string output)
    {
        string parent = Path.GetFullPath(output);
        Directory.CreateDirectory(parent);
        for (var now = DateTimeOffset.Now; ; now = now.AddSeconds(1))
        {
            string folder = Path.Combine(parent, "diag-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            if (Directory.Exists(folder) || File.Exists(folder + ".zip"))
                continue;
            Directory.CreateDirectory(folder);
            string eventsPath = Path.Combine(folder, "events.jsonl");
            try
            {
                var stream = new FileStream(eventsPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                return new DiagnosticLog(folder, new StreamWriter(stream));
            }
            catch (IOException) when (File.Exists(eventsPath))
            {
                // Another run reserved this timestamp.
            }
        }
    }

    public void WriteInventory(Inventory inventory)
    {
        File.WriteAllText(Path.Combine(Folder, "inventory.json"), JsonSerializer.Serialize(inventory, InventoryJson));
        Summary = inventory.Format();
    }

    public void StartCapture(bool padClips)
    {
        savePadClips = padClips;
        wallTime = DateTimeOffset.Now;
        clock = Stopwatch.GetTimestamp();
    }

    public void SetPadClipFormat(WaveFormat format)
    {
        lock (gate)
            padClipFormat = format;
    }

    public void WritePadAudio(ReadOnlySpan<byte> packet, bool silent, long qpcPosition)
    {
        lock (gate)
        {
            if (padClipFormat is not { } format || padClips.Count == 0)
                return;

            double packetStartMs = qpcPosition != 0
                ? qpcPosition / 10_000.0 - clock * (1000.0 / Stopwatch.Frequency)
                : Now().ElapsedMs - packet.Length * 1000.0 / format.AverageBytesPerSecond;
            while (padClips.TryPeek(out var clip) && clip.Write(format, packet, silent, packetStartMs))
                padClips.Dequeue().Finish(format);
            if (padClips.Count == 0)
                padClipsDrained?.TrySetResult();
        }
    }

    public void OpenedHid() => Interlocked.Increment(ref hidOpened);
    public void OpenedAudio() => Interlocked.Increment(ref audioOpened);

    public void Write(Func<EventTime, DiagnosticEvent> create)
    {
        lock (gate)
            WriteEvent(create(Now()));
    }

    public void Error(string message)
    {
        lock (gate)
        {
            errors ??= new StreamWriter(Path.Combine(Folder, "errors.txt"));
            errors.WriteLine($"{DateTimeOffset.Now:O}  {message}");
            errorCount++;
        }
    }

    public string? Label(string input)
    {
        lock (gate)
        {
            if (finished)
                return null;
            if (label is null && input.Length > 0)
            {
                label = input;
                var start = Now();
                WriteEvent(new MarkerEvent(start, "start", label));
                if (savePadClips && PadClip.MatchesLabel(label))
                {
                    long number = (markers + 1) / 2;
                    currentClip = new PadClip(Path.Combine(Folder, PadClip.FileName(number, label)), start.ElapsedMs);
                    padClips.Enqueue(currentClip);
                }
                return $"Started: {label}. Press Enter to end the segment.";
            }
            if (label is not null && input.Length == 0)
            {
                string ended = label;
                EndLabel();
                return $"Ended: {ended}. Type a label for the next segment.";
            }
            return label is null ? null : "Press Enter to end the current segment first.";
        }
    }

    public async Task EndCaptureAsync()
    {
        Task drained;
        lock (gate)
        {
            finished = true;
            EndLabel();
            if (padClipFormat is null || padClips.Count == 0)
                return;
            padClipsDrained = new(TaskCreationOptions.RunContinuationsAsynchronously);
            drained = padClipsDrained.Task;
        }

        // Let the recorder deliver packets that straddle the final marker.
        await Task.WhenAny(drained, Task.Delay(150));
    }

    public string Finish(bool captured)
    {
        lock (gate)
        {
            finished = true;
            if (captured)
            {
                EndLabel();
                if (padClipFormat is { } format)
                    while (padClips.TryDequeue(out var clip))
                        clip.Finish(format);
                Summary += FormattableString.Invariant($"""

                    Capture session
                      Duration: {Now().ElapsedMs / 1000:F3} seconds
                      HID interfaces opened: {hidOpened}
                      HID reports: {hidReports}
                      Audio endpoints opened: {audioOpened}
                      Audio blocks (50 ms): {audioBlocks}
                      Label markers: {markers}
                    """);
                Summary += FormattableString.Invariant($"""


                    Segment audio (50 ms blocks)
                    Label	Blocks	Max RMS dBFS	Median RMS dBFS	Blocks above {SegmentNoiseThresholdDbfs} dBFS	Top FFT peak pairs (Hz, count)
                    {segmentRows}
                    """);
            }
            Summary += $"Errors: {errorCount}{(errorCount > 0 ? " (see errors.txt)" : "")}{Environment.NewLine}";
            File.WriteAllText(Path.Combine(Folder, "summary.txt"), Summary);
            Dispose();
            string zip = Folder + ".zip";
            ZipFile.CreateFromDirectory(Folder, zip);
            return zip;
        }
    }

    private EventTime Now()
    {
        TimeSpan elapsed = Stopwatch.GetElapsedTime(clock);
        return new(wallTime + elapsed, elapsed.TotalMilliseconds);
    }

    private void EndLabel()
    {
        if (label is null)
            return;
        var end = Now();
        WriteEvent(new MarkerEvent(end, "end", label));
        if (currentClip is not null)
            currentClip.EndMs = Math.Min(currentClip.EndMs, end.ElapsedMs);
        currentClip = null;
        AppendSegmentRow(label);
        label = null;
    }

    private void AppendSegmentRow(string segmentLabel)
    {
        var name = segmentLabel.Replace('\t', ' ');
        var levels = segmentBlocks.Select(block => block.RmsDbfs).Order().ToArray();
        if (levels.Length == 0)
        {
            segmentRows.AppendLine($"{name}\t0\t-\t-\t0\t-");
            return;
        }

        double median = (levels[(levels.Length - 1) / 2] + levels[levels.Length / 2]) / 2;
        int aboveNoise = levels.Count(level => level > SegmentNoiseThresholdDbfs);
        var peaks = string.Join(", ", segmentBlocks
            .Where(block => block.RmsDbfs > SegmentNoiseThresholdDbfs && block.PeaksHz.Length == 2)
            .Select(block => (Low: Math.Round(block.PeaksHz.Min()), High: Math.Round(block.PeaksHz.Max())))
            .GroupBy(pair => pair)
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
            .Take(3)
            .Select(group => FormattableString.Invariant($"{group.Key.Low}/{group.Key.High} ({group.Count()})")));
        segmentRows.AppendLine(FormattableString.Invariant(
            $"{name}\t{levels.Length}\t{levels[^1]:F2}\t{median:F2}\t{aboveNoise}\t{(peaks.Length == 0 ? "-" : peaks)}"));
        segmentBlocks.Clear();
    }

    private void WriteEvent(DiagnosticEvent item)
    {
        events.WriteLine(JsonSerializer.Serialize(item, item.GetType(), DiagnosticData.EventJson));
        if (item is HidInputEvent)
            hidReports++;
        else if (item is AudioBlockEvent block)
        {
            audioBlocks++;
            if (label is not null)
                segmentBlocks.Add(block);
        }
        else if (item is MarkerEvent)
            markers++;
    }

    public void Dispose()
    {
        events.Dispose();
        errors?.Dispose();
        foreach (var clip in padClips)
            clip.Dispose();
    }
}
