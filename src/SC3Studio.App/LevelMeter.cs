using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace SC3Studio.App;

/// <summary>Segmented vertical level meter with a peak-hold segment. Levels are linear amplitude (0 to 1),
/// drawn on a fixed −60 to 0 dB scale shared with <see cref="DecibelScale"/>.</summary>
public sealed class LevelMeter : FrameworkElement
{
    internal const double FloorDb = -60;
    private const double Step = 3, Lit = 2;

    public static readonly DependencyProperty LevelProperty = Register(nameof(Level), 0d);
    public static readonly DependencyProperty PeakProperty = Register(nameof(Peak), 0d);
    public static readonly DependencyProperty TrackBrushProperty = Register(nameof(TrackBrush), (Brush?)null);
    public static readonly DependencyProperty FillBrushProperty = Register(nameof(FillBrush), (Brush?)null);
    public static readonly DependencyProperty PeakBrushProperty = Register(nameof(PeakBrush), (Brush?)null);

    public double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
    public double Peak { get => (double)GetValue(PeakProperty); set => SetValue(PeakProperty, value); }
    public Brush? TrackBrush { get => (Brush?)GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public Brush? FillBrush { get => (Brush?)GetValue(FillBrushProperty); set => SetValue(FillBrushProperty, value); }
    public Brush? PeakBrush { get => (Brush?)GetValue(PeakBrushProperty); set => SetValue(PeakBrushProperty, value); }

    private static DependencyProperty Register<T>(string name, T value) =>
        DependencyProperty.Register(name, typeof(T), typeof(LevelMeter),
            new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    internal static double FromDb(double db) => Math.Clamp((db - FloorDb) / -FloorDb, 0, 1);

    private static double Fraction(double level) => level <= 0 ? 0 : FromDb(20 * Math.Log10(level));

    protected override void OnRender(DrawingContext context)
    {
        double w = ActualWidth, h = ActualHeight;
        int count = (int)(h / Step);
        if (count <= 0)
            return;
        int lit = (int)Math.Round(Fraction(Level) * count);
        int peak = (int)Math.Round(Fraction(Peak) * count) - 1;
        for (int i = 0; i < count; i++)
        {
            var brush = i == peak && peak >= lit ? PeakBrush : i < lit ? FillBrush : TrackBrush;
            context.DrawRectangle(brush, null, new Rect(0, h - (i + 1) * Step, w, Lit));
        }
    }
}

/// <summary>Between fader and meter: the fader's dB range at its ends (MaxDb at the top, MinDb at the bottom, next to the fader)
/// and unlabelled meter ticks at 0, −6, −12, −24, −36 and −48 dB (next to the meter). Intermediate fader marks are not drawn,
/// because the position-to-dB mapping depends on each channel's curve.</summary>
public sealed class DecibelScale : FrameworkElement
{
    private static readonly int[] MeterMarks = [0, -6, -12, -24, -36, -48];

    public static readonly DependencyProperty ForegroundProperty = Register(nameof(Foreground), (Brush?)null);
    public static readonly DependencyProperty MinDbProperty = Register(nameof(MinDb), -96d);
    public static readonly DependencyProperty MaxDbProperty = Register(nameof(MaxDb), 0d);

    public Brush? Foreground { get => (Brush?)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public double MinDb { get => (double)GetValue(MinDbProperty); set => SetValue(MinDbProperty, value); }
    public double MaxDb { get => (double)GetValue(MaxDbProperty); set => SetValue(MaxDbProperty, value); }

    private static DependencyProperty Register<T>(string name, T value) =>
        DependencyProperty.Register(name, typeof(T), typeof(DecibelScale),
            new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender));

    protected override Size MeasureOverride(Size availableSize) => new(22, 0);

    private static string Label(double db) =>
        db <= -95.9 ? "−∞" : db < -0.05 ? "−" + Math.Round(-db) : db > 0.05 ? "+" + Math.Round(db) : "0";

    protected override void OnRender(DrawingContext context)
    {
        double h = ActualHeight, w = ActualWidth;
        foreach (int mark in MeterMarks)
            context.DrawRectangle(Foreground, null, new Rect(w - 3, Math.Clamp(h - LevelMeter.FromDb(mark) * h, 0, h - 1), 3, 1));

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var face = new Typeface("Consolas");
        FormattedText Text(double db) =>
            new(Label(db), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, 10, Foreground, dpi);
        var top = Text(MaxDb);
        var bottom = Text(MinDb);
        context.DrawText(top, new Point(0, 0));
        context.DrawText(bottom, new Point(0, Math.Max(top.Height, h - bottom.Height)));
    }
}
