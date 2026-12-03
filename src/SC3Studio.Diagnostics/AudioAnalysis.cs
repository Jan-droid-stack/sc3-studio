using System.Numerics;
using NAudio.Dsp;
using Complex = NAudio.Dsp.Complex;

namespace SC3Studio.Diagnostics;

internal sealed class AudioAnalysis(int sampleRate, int channels)
{
    private double noiseFloorDbfs = -60;

    public (double RmsDbfs, double[] PeaksHz) Analyze(ReadOnlySpan<float> samples)
    {
        double sum = 0;
        foreach (float sample in samples)
            sum += (double)sample * sample;
        double rms = Math.Max(-120, 10 * Math.Log10(sum / samples.Length));
        bool aboveNoise = rms >= Math.Max(-85, noiseFloorDbfs + 12);

        // Follow quieter blocks quickly, and let louder blocks raise the estimate slowly.
        noiseFloorDbfs += (Math.Clamp(rms, -95, -30) - noiseFloorDbfs) *
            (rms < noiseFloorDbfs ? 0.20 : 0.01);
        return (Math.Round(rms, 2), aboveNoise ? FindPeaks(samples, sampleRate, channels) : []);
    }

    internal static double[] FindPeaks(ReadOnlySpan<float> samples, int sampleRate, int channels)
    {
        int frames = samples.Length / channels;
        int size = (int)BitOperations.RoundUpToPowerOf2((uint)frames * 2);
        var spectrum = new Complex[size];
        var power = new double[size / 2 + 1];
        for (int channel = 0; channel < channels; channel++)
        {
            Array.Clear(spectrum);
            for (int frame = 0; frame < frames; frame++)
                spectrum[frame].X = samples[frame * channels + channel] *
                    (float)FastFourierTransform.HannWindow(frame, frames);
            FastFourierTransform.FFT(true, BitOperations.Log2((uint)size), spectrum);
            for (int bin = 0; bin < power.Length; bin++)
                power[bin] += (double)spectrum[bin].X * spectrum[bin].X + (double)spectrum[bin].Y * spectrum[bin].Y;
        }

        var maxima = Enumerable.Range(1, power.Length - 2)
            .Where(bin => power[bin] > power[bin - 1] && power[bin] >= power[bin + 1])
            .OrderByDescending(bin => power[bin]).ToArray();
        if (maxima.Length == 0)
            return [];

        int strongest = maxima[0];
        double binHz = (double)sampleRate / size;
        double separation = 2.0 * sampleRate / frames;
        return maxima.Where(bin => bin == strongest ||
                (Math.Abs(bin - strongest) * binHz >= separation && power[bin] >= power[strongest] * 0.003))
            .Take(2).Select(bin =>
            {
                double left = Math.Log(Math.Max(power[bin - 1], double.Epsilon));
                double center = Math.Log(power[bin]);
                double right = Math.Log(Math.Max(power[bin + 1], double.Epsilon));
                double offset = 0.5 * (left - right) / (left - 2 * center + right);
                return Math.Round((bin + offset) * binHz, 2);
            }).ToArray();
    }
}
