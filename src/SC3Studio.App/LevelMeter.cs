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

/// <summary>dB marks for the level meter (0, −6, −12, −24, −36, −48), right-aligned.</summary>
public sealed class DecibelScale : FrameworkElement
{
    private static readonly int[] Marks = [0, -6, -12, -24, -36, -48];

    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(nameof(Foreground), typeof(Brush),
        typeof(DecibelScale), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush? Foreground { get => (Brush?)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    protected override Size MeasureOverride(Size availableSize) => new(20, 0);

    protected override void OnRender(DrawingContext context)
    {
        double h = ActualHeight, w = ActualWidth;
        var face = new Typeface("Consolas");
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double lastLabel = double.NegativeInfinity;
        foreach (int mark in Marks)
        {
            double y = h - LevelMeter.FromDb(mark) * h;
            context.DrawRectangle(Foreground, null, new Rect(w - 2, Math.Clamp(y, 0, h - 1), 2, 1));
            // On short meters, skip a label that would overlap the one above it; its tick stays.
            var text = new FormattedText(mark == 0 ? "0" : "−" + -mark, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                face, 10, Foreground, dpi);
            double top = Math.Clamp(y - text.Height / 2, 0, Math.Max(0, h - text.Height));
            if (top < lastLabel)
                continue;
            lastLabel = top + text.Height;
            context.DrawText(text, new Point(w - text.Width - 3, top));
        }
    }
}
