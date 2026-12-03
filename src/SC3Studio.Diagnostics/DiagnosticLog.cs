using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace SC3Studio.Diagnostics;

internal sealed class DiagnosticLog : IDisposable
{
    private static readonly JsonSerializerOptions InventoryJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly object gate = new();
    private readonly StreamWriter events;
    private StreamWriter? errors;
    private long clock;
    private DateTimeOffset wallTime;
    private string? label;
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

    public void StartCapture()
    {
        wallTime = DateTimeOffset.Now;
        clock = Stopwatch.GetTimestamp();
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
                WriteEvent(new MarkerEvent(Now(), "start", label));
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

    public string Finish(bool captured)
    {
        lock (gate)
        {
            finished = true;
            if (captured)
            {
                EndLabel();
                Summary += FormattableString.Invariant($"""

                    Capture session
                      Duration: {Now().ElapsedMs / 1000:F3} seconds
                      HID interfaces opened: {hidOpened}
                      HID reports: {hidReports}
                      Audio endpoints opened: {audioOpened}
                      Audio blocks (50 ms): {audioBlocks}
                      Label markers: {markers}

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
        WriteEvent(new MarkerEvent(Now(), "end", label));
        label = null;
    }

    private void WriteEvent(DiagnosticEvent item)
    {
        events.WriteLine(JsonSerializer.Serialize(item, item.GetType(), DiagnosticData.EventJson));
        if (item is HidInputEvent)
            hidReports++;
        else if (item is AudioBlockEvent)
            audioBlocks++;
        else if (item is MarkerEvent)
            markers++;
    }

    public void Dispose()
    {
        events.Dispose();
        errors?.Dispose();
    }
}
