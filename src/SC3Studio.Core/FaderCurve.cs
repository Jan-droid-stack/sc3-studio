namespace SC3Studio.Core;

public enum FaderCurveKind { Linear, Logarithmic, Custom }

public readonly record struct FaderPoint(double X, double Y);

public sealed record FaderCurveOptions(
    FaderCurveKind Kind = FaderCurveKind.Linear,
    double MinVolume = 0,
    double MaxVolume = 1,
    double BottomDeadZone = 0,
    double TopDeadZone = 0,
    double FineStep = 0.01,
    double LogFloorDb = -60,
    IReadOnlyList<FaderPoint>? Points = null);

public sealed class FaderCurve
{
    private readonly FaderCurveOptions options;
    private readonly FaderPoint[] points;
    private readonly double travelEnd;
    private readonly double logFloor;

    public FaderCurve(FaderCurveOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!Enum.IsDefined(options.Kind))
            throw new ArgumentOutOfRangeException(nameof(options), "Unknown curve kind.");
        if (!IsUnit(options.MinVolume) || !IsUnit(options.MaxVolume) || options.MinVolume >= options.MaxVolume)
            throw new ArgumentOutOfRangeException(nameof(options), "Volume limits must satisfy 0 <= min < max <= 1.");
        travelEnd = 1 - options.TopDeadZone;
        if (!IsUnit(options.BottomDeadZone) || !IsUnit(options.TopDeadZone) || options.BottomDeadZone >= travelEnd)
            throw new ArgumentOutOfRangeException(nameof(options), "Dead zones must be in [0, 1] and leave positive travel.");
        if (!IsUnit(options.FineStep) || options.FineStep == 0)
            throw new ArgumentOutOfRangeException(nameof(options), "Fine step must be greater than 0 and at most 1.");
        if (options.LogFloorDb is not (>= -120 and <= -1))
            throw new ArgumentOutOfRangeException(nameof(options), "Log floor must be between -120 and -1 dB.");

        this.options = options;
        logFloor = Math.Pow(10, options.LogFloorDb / 20);
        points = options.Points?.ToArray() ?? [];
        if (options.Kind == FaderCurveKind.Custom || options.Points is not null)
            ValidatePoints(points);
    }

    public double ToVolume(double position)
    {
        CheckUnit(position, nameof(position));
        if (position <= options.BottomDeadZone)
            return options.MinVolume;
        if (position >= travelEnd)
            return options.MaxVolume;

        double t = (position - options.BottomDeadZone) / (travelEnd - options.BottomDeadZone);
        double scalar = options.Kind switch
        {
            FaderCurveKind.Logarithmic => (Math.Pow(logFloor, 1 - t) - logFloor) / (1 - logFloor),
            FaderCurveKind.Custom => Interpolate(t, inverse: false),
            _ => t
        };
        return options.MinVolume + scalar * (options.MaxVolume - options.MinVolume);
    }

    // Each dead zone maps to one volume. Its inner edge is the canonical inverse.
    public double ToPosition(double volume)
    {
        CheckUnit(volume, nameof(volume));
        if (volume <= options.MinVolume)
            return options.BottomDeadZone;
        if (volume >= options.MaxVolume)
            return travelEnd;

        double scalar = (volume - options.MinVolume) / (options.MaxVolume - options.MinVolume);
        double t = options.Kind switch
        {
            FaderCurveKind.Logarithmic => 1 - Math.Log(logFloor + scalar * (1 - logFloor)) / Math.Log(logFloor),
            FaderCurveKind.Custom => Interpolate(scalar, inverse: true),
            _ => scalar
        };
        return options.BottomDeadZone + t * (travelEnd - options.BottomDeadZone);
    }

    public double AdjustVolume(double volume, int steps)
    {
        CheckUnit(volume, nameof(volume));
        return Math.Clamp(volume + steps * options.FineStep, options.MinVolume, options.MaxVolume);
    }

    private double Interpolate(double value, bool inverse)
    {
        double Input(FaderPoint point) => inverse ? point.Y : point.X;
        double Output(FaderPoint point) => inverse ? point.X : point.Y;

        double inputStart = Input(points[0]);
        double inputSpan = Input(points[^1]) - inputStart;
        double outputStart = Output(points[0]);
        double outputSpan = Output(points[^1]) - outputStart;
        for (int i = 1; i < points.Length; i++)
        {
            double right = (Input(points[i]) - inputStart) / inputSpan;
            if (value > right)
                continue;

            double left = (Input(points[i - 1]) - inputStart) / inputSpan;
            double low = (Output(points[i - 1]) - outputStart) / outputSpan;
            double high = (Output(points[i]) - outputStart) / outputSpan;
            return low + (value - left) / (right - left) * (high - low);
        }

        return 1;
    }

    private static void ValidatePoints(FaderPoint[] points)
    {
        if (points.Length < 2)
            throw new ArgumentException("Custom curves need at least two control points.", nameof(FaderCurveOptions.Points));
        for (int i = 0; i < points.Length; i++)
        {
            if (!IsUnit(points[i].X) || !IsUnit(points[i].Y))
                throw new ArgumentException("Custom point coordinates must be in [0, 1].", nameof(FaderCurveOptions.Points));
            if (i > 0 && (points[i].X <= points[i - 1].X || points[i].Y <= points[i - 1].Y))
                throw new ArgumentException("Custom point X and Y coordinates must both strictly increase.", nameof(FaderCurveOptions.Points));
        }
    }

    private static bool IsUnit(double value) => value is >= 0 and <= 1;

    private static void CheckUnit(double value, string name)
    {
        if (!IsUnit(value))
            throw new ArgumentOutOfRangeException(name, "Value must be in [0, 1].");
    }
}
