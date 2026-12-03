using NAudio.Wave;

namespace SC3Studio.Diagnostics;

internal sealed class PadClip(string path, double startMs) : IDisposable
{
    private WaveFileWriter? writer;

    public double EndMs { get; set; } = startMs + 10_000;

    public static bool MatchesLabel(string label) => label.Contains("pad", StringComparison.OrdinalIgnoreCase);

    public static string FileName(long number, string label)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string safe = string.Concat(label.Take(100).Select(ch => invalid.Contains(ch) ? '_' : ch)).TrimEnd(' ', '.');
        return FormattableString.Invariant($"clip-{number}-{safe}.wav");
    }

    public bool Write(WaveFormat format, ReadOnlySpan<byte> packet, bool silent, double packetStartMs)
    {
        int frames = packet.Length / format.BlockAlign;
        double framesPerMs = format.SampleRate / 1000.0;
        int FrameAt(double timeMs) => (int)Math.Clamp(Math.Ceiling((timeMs - packetStartMs) * framesPerMs), 0, frames);

        int first = FrameAt(startMs);
        int end = FrameAt(EndMs);
        long limit = 10L * format.SampleRate * format.BlockAlign;
        int count = (int)Math.Min(Math.Max(0, end - first) * format.BlockAlign, limit - (writer?.Length ?? 0));
        if (count > 0)
        {
            writer ??= new WaveFileWriter(path, format);
            if (silent)
            {
                var silence = new byte[count];
                if (format.BitsPerSample == 8)
                    Array.Fill(silence, (byte)128);
                writer.Write(silence);
            }
            else
            {
                writer.Write(packet.Slice(first * format.BlockAlign, count));
            }
        }

        return packetStartMs + frames / framesPerMs >= EndMs || writer?.Length >= limit;
    }

    public void Finish(WaveFormat format)
    {
        writer ??= new WaveFileWriter(path, format);
        Dispose();
    }

    public void Dispose() => writer?.Dispose();
}
