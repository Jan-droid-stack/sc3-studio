using System.Buffers.Binary;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace SC3Studio.Diagnostics;

[SupportedOSPlatform("windows")]
internal static class AudioCapture
{
    private static readonly Guid FloatSubFormat = new("00000003-0000-0010-8000-00AA00389B71");
    private static readonly Guid PcmSubFormat = new("00000001-0000-0010-8000-00AA00389B71");
    private delegate float ReadSample(ReadOnlySpan<byte> sample);

    public static async Task ReadAsync(AudioEndpoint endpoint, DiagnosticLog log, bool savePadClips, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            using var enumerator = new MMDeviceEnumerator();
            using var device = enumerator.GetDevice(endpoint.DeviceId);
            await using var recorder = new WasapiRecorderBuilder()
                .WithDevice(device).WithSharedMode().WithBufferLength(50).Build();

            var format = recorder.WaveFormat;
            int sampleBytes = format.BitsPerSample / 8;
            var read = GetReader(format);
            var block = new float[(int)Math.Round(format.SampleRate / 20.0) * format.Channels];
            var analysis = new AudioAnalysis(format.SampleRate, format.Channels);
            int used = 0;
            if (savePadClips)
                log.SetPadClipFormat(format);
            recorder.DataAvailable += (bytes, flags, _, qpcPosition) =>
            {
                if ((flags & AudioClientBufferFlags.DataDiscontinuity) != 0)
                    used = 0;
                bool silent = (flags & AudioClientBufferFlags.Silent) != 0;
                if (savePadClips)
                    log.WritePadAudio(bytes, silent, (flags & AudioClientBufferFlags.TimestampError) == 0 ? qpcPosition : 0);
                for (int frame = 0; frame + format.BlockAlign <= bytes.Length && !token.IsCancellationRequested;
                    frame += format.BlockAlign)
                {
                    for (int channel = 0; channel < format.Channels; channel++)
                    {
                        float value = silent ? 0 : read(bytes.Slice(frame + channel * sampleBytes, sampleBytes));
                        block[used++] = float.IsFinite(value) ? value : 0;
                    }
                    if (used == block.Length)
                    {
                        var result = analysis.Analyze(block);
                        log.Write(time => new AudioBlockEvent(time, endpoint.DeviceId, result.RmsDbfs, result.PeaksHz));
                        used = 0;
                    }
                }
            };

            var stopped = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
            recorder.RecordingStopped += (_, args) => stopped.TrySetResult(args.Exception);
            recorder.StartRecording();
            log.OpenedAudio();
            var failure = await stopped.Task.WaitAsync(token);
            if (failure is not null)
                log.Error($"Audio capture stopped ({endpoint.FriendlyName}, {endpoint.DeviceId}): {failure.Message}");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            log.Error($"Audio capture failed ({endpoint.FriendlyName}, {endpoint.DeviceId}): {ex.Message}");
        }
    }

    private static ReadSample GetReader(WaveFormat format)
    {
        WaveFormatEncoding encoding = format.Encoding;
        if (format is WaveFormatExtensible extensible)
        {
            if (extensible.SubFormat == FloatSubFormat)
                encoding = WaveFormatEncoding.IeeeFloat;
            else if (extensible.SubFormat == PcmSubFormat)
                encoding = WaveFormatEncoding.Pcm;
        }
        return (encoding, format.BitsPerSample) switch
        {
            (WaveFormatEncoding.IeeeFloat, 32) => BinaryPrimitives.ReadSingleLittleEndian,
            (WaveFormatEncoding.IeeeFloat, 64) => sample => (float)BinaryPrimitives.ReadDoubleLittleEndian(sample),
            (WaveFormatEncoding.Pcm, 8) => sample => (sample[0] - 128) / 128f,
            (WaveFormatEncoding.Pcm, 16) => sample => BinaryPrimitives.ReadInt16LittleEndian(sample) / 32768f,
            (WaveFormatEncoding.Pcm, 24) => sample => ((sample[0] << 8) | (sample[1] << 16) | (sample[2] << 24)) / 2147483648f,
            (WaveFormatEncoding.Pcm, 32) => sample => BinaryPrimitives.ReadInt32LittleEndian(sample) / 2147483648f,
            _ => throw new NotSupportedException($"Unsupported WASAPI capture format: {format}.")
        };
    }
}
