using System.Globalization;
using System.Runtime.Versioning;

namespace SC3Studio.Diagnostics;

internal static class Program
{
    private const string Help = """
        SC3 Studio read-only diagnostics

        inventory [--vid XXXX --pid YYYY] [--out DIR]
        capture [--audio [--pad-clips]] [--seconds N] [--vid XXXX --pid YYYY] [--out DIR]
        --help

        With no command, run inventory. IDs are four hex digits and must be specified together.
        The output directory defaults to logs under the current directory.
        In capture, type a label then Enter to begin a segment, Enter again to end it,
        or q then Enter (or Ctrl+C) to stop.
        """;

    private static async Task<int> Main(string[] args)
    {
        if (args.Contains("--help", StringComparer.Ordinal))
        {
            Console.WriteLine(Help);
            return 0;
        }

        Options options;
        try { options = Options.Parse(args); }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Help);
            return 2;
        }

        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("SC3 Studio diagnostics requires Windows.");
            return 1;
        }

        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler cancel = (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            using var log = DiagnosticLog.Create(options.Output);
            var inventory = DeviceInventory.Read(options.UsbOverride, log.Error);
            log.WriteInventory(inventory);
            Console.Write(log.Summary);
            if (options.Capture)
                await CaptureAsync(options, inventory, log, stop.Token);
            string zip = log.Finish(options.Capture);
            Console.WriteLine($"Diagnostic ZIP: {zip}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Diagnostics failed: {ex.Message}");
            return 1;
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }
    }

    [SupportedOSPlatform("windows")]
    private static async Task CaptureAsync(
        Options options, Inventory inventory, DiagnosticLog log, CancellationToken stop)
    {
        Console.WriteLine("""

            Suggested capture checklist
              Move each fader slowly all the way down and back up.
              Press each button and pad once. Include the mute button.
              Turn each knob. If relevant, plug or unplug the headset.
              Label each action separately so it can be matched to the reports.

            Type a label and press Enter to start a segment. Press Enter again to end it.
            Type q and press Enter, or use Ctrl+C to stop.
            """);

        using var session = CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var capture = new CancellationTokenSource();
        log.StartCapture(options.PadClips);
        if (options.PadClips)
            Console.WriteLine("WAV clips will be saved only for segments labelled with \"pad\" (case-insensitive).");
        if (options.Seconds is { } seconds)
            session.CancelAfter(TimeSpan.FromSeconds(seconds));

        CancellationToken token = session.Token;
        List<Task> readers = [];
        foreach (var hid in inventory.Hid.Where(item => item.IsCandidate))
            readers.Add(Task.Run(() => HidCapture.ReadAsync(hid, log, capture.Token)));

        if (options.Audio)
        {
            var inputs = inventory.Audio.Where(item => item.Direction == "Capture" && item.State == "Active").ToArray();
            if (inputs.Length == 0)
                Console.WriteLine("No active SC3 audio capture endpoint found.");
            foreach (var endpoint in inputs)
                readers.Add(Task.Run(() => AudioCapture.ReadAsync(endpoint, log,
                    options.PadClips && endpoint == inputs[0], capture.Token)));
        }

        var quit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Windows console line input can block past cancellation. Only this background thread waits for it.
        var console = new Thread(() =>
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (Console.ReadLine() is not { } line)
                    {
                        if (options.Seconds is null)
                            quit.TrySetResult();
                        break;
                    }
                    string input = line.Trim();
                    if (input.Equals("q", StringComparison.OrdinalIgnoreCase))
                    {
                        quit.TrySetResult();
                        break;
                    }
                    if (!token.IsCancellationRequested && log.Label(input) is { } feedback)
                        Console.WriteLine(feedback);
                }
            }
            catch (IOException)
            {
                quit.TrySetResult();
            }
        }) { IsBackground = true, Name = "Diagnostic console input" };
        console.Start();
        try { await quit.Task.WaitAsync(token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            session.Cancel();
            try { await log.EndCaptureAsync(); }
            finally
            {
                capture.Cancel();
                await Task.WhenAll(readers);
            }
        }
    }

    private sealed record Options(bool Capture, bool Audio, bool PadClips, int? Seconds, UsbId? UsbOverride, string Output)
    {
        public static Options Parse(string[] args)
        {
            bool capture = args.Length > 0 && args[0] == "capture";
            bool audio = false;
            bool padClips = false;
            int? seconds = null;
            int? vid = null;
            int? pid = null;
            string output = "logs";
            int firstOption = args.Length > 0 && (capture || args[0] == "inventory") ? 1 : 0;

            for (int i = firstOption; i < args.Length; i++)
            {
                string option = args[i];
                string Value() => ++i < args.Length && !args[i].StartsWith("--", StringComparison.Ordinal)
                    ? args[i] : throw new ArgumentException($"Missing value for {option}.");
                switch (option)
                {
                    case "--audio" when capture:
                        audio = true;
                        break;
                    case "--pad-clips" when capture:
                        padClips = true;
                        break;
                    case "--seconds" when capture:
                        if (!int.TryParse(Value(), NumberStyles.None, CultureInfo.InvariantCulture, out int limit)
                            || limit is < 1 or > 4_294_967)
                            throw new ArgumentException("--seconds requires a positive whole number within the timer range.");
                        seconds = limit;
                        break;
                    case "--vid":
                        vid = ParseId(Value(), option);
                        break;
                    case "--pid":
                        pid = ParseId(Value(), option);
                        break;
                    case "--out":
                        output = Value();
                        if (string.IsNullOrWhiteSpace(output))
                            throw new ArgumentException("--out requires a directory.");
                        break;
                    default:
                        throw new ArgumentException($"Unknown command or option: {option}.");
                }
            }

            if ((vid is null) != (pid is null))
                throw new ArgumentException("--vid and --pid must be supplied together.");
            if (padClips && !audio)
                throw new ArgumentException("--pad-clips requires --audio.");
            return new(capture, audio, padClips, seconds, vid is { } v && pid is { } p ? new UsbId(v, p) : null, output);
        }

        private static int ParseId(string value, string option) =>
            value.Length == 4 && int.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int id)
                ? id : throw new ArgumentException($"{option} requires four hex digits.");
    }
}
