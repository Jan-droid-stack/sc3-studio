using System.Windows;
using System.Windows.Media;

namespace SC3Studio.App;

/// <summary>Slim vertical level bar with a peak-hold tick. Levels are linear amplitude (0 to 1), drawn on a -60 to 0 dB scale.</summary>
public sealed class LevelMeter : FrameworkElement
{
    private const double FloorDb = -60;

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

    private static double Fraction(double level) =>
        level <= 0 ? 0 : Math.Clamp((20 * Math.Log10(level) - FloorDb) / -FloorDb, 0, 1);

    protected override void OnRender(DrawingContext context)
    {
        double w = ActualWidth, h = ActualHeight;
        context.DrawRoundedRectangle(TrackBrush, null, new Rect(0, 0, w, h), 2, 2);
        double fill = Fraction(Level) * h;
        context.DrawRoundedRectangle(FillBrush, null, new Rect(0, h - fill, w, fill), 2, 2);
        double peak = Fraction(Peak);
        if (peak > 0)
            context.DrawRectangle(PeakBrush, null, new Rect(0, Math.Min(h - 2, h - peak * h), w, 2));
    }
}
