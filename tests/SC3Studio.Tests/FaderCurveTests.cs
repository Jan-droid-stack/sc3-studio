using SC3Studio.Core;
using Xunit;

namespace SC3Studio.Tests;

public sealed class FaderCurveTests
{
    [Theory]
    [InlineData(FaderCurveKind.Linear, 0.5)]
    [InlineData(FaderCurveKind.Logarithmic, 0.0306534300317155)]
    [InlineData(FaderCurveKind.Custom, 0.4)]
    public void CurvesMapEndpointsAndMidpointAndRoundTrip(FaderCurveKind kind, double midpoint)
    {
        var curve = new FaderCurve(new(Kind: kind, Points: [new(0, 0), new(0.25, 0.1), new(1, 1)]));
        Assert.Equal(0, curve.ToVolume(0));
        Assert.Equal(midpoint, curve.ToVolume(0.5), 12);
        Assert.Equal(1, curve.ToVolume(1));
        for (int i = 0; i <= 100; i++)
        {
            double value = i / 100.0;
            Assert.Equal(value, curve.ToPosition(curve.ToVolume(value)), 10);
            Assert.Equal(value, curve.ToVolume(curve.ToPosition(value)), 10);
        }
    }

    [Fact]
    public void DeadZonesSaturateAndInverseReturnsTheirInnerEdges()
    {
        var curve = new FaderCurve(new(MinVolume: 0.2, MaxVolume: 0.8, BottomDeadZone: 0.1, TopDeadZone: 0.2));
        Assert.Equal(0.2, curve.ToVolume(0));
        Assert.Equal(0.2, curve.ToVolume(0.1));
        Assert.Equal(0.5, curve.ToVolume(0.45), 12);
        Assert.Equal(0.8, curve.ToVolume(0.8));
        Assert.Equal(0.8, curve.ToVolume(1));
        Assert.Equal(0.1, curve.ToPosition(0));
        Assert.Equal(0.1, curve.ToPosition(0.2));
        Assert.Equal(0.8, curve.ToPosition(0.8));
        Assert.Equal(0.8, curve.ToPosition(1));
        Assert.Equal(0.45, curve.ToPosition(curve.ToVolume(0.45)), 12);
    }

    [Fact]
    public void CustomPointSpansMapToFullTravelAndVolume()
    {
        var curve = new FaderCurve(new(FaderCurveKind.Custom, Points: [new(0.2, 0.1), new(0.5, 0.2), new(0.8, 0.9)]));
        Assert.Equal(0, curve.ToVolume(0));
        Assert.Equal(0.125, curve.ToVolume(0.5), 12);
        Assert.Equal(0.5, curve.ToPosition(0.125), 12);
        Assert.Equal(1, curve.ToVolume(1));
    }

    [Fact]
    public void LogFloorCanBeConfigured()
    {
        var curve = new FaderCurve(new(FaderCurveKind.Logarithmic, LogFloorDb: -40));
        Assert.Equal(1.0 / 11, curve.ToVolume(0.5), 12);
        Assert.Equal(0.5, curve.ToPosition(1.0 / 11), 12);
    }

    [Fact]
    public void RejectsInvalidCustomPoints()
    {
        Assert.Contains("at least two", Reject([new(0, 0)]).Message);
        Assert.Contains("in [0, 1]", Reject([new(0, 0), new(1, 1.1)]).Message);
        Assert.Contains("strictly increase", Reject([new(0, 0), new(0, 1)]).Message);
        Assert.Contains("strictly increase", Reject([new(1, 0), new(0, 1)]).Message);
        Assert.Contains("strictly increase", Reject([new(0, 0), new(1, 0)]).Message);
        Assert.Contains("strictly increase", Reject([new(0, 1), new(1, 0)]).Message);

        static ArgumentException Reject(FaderPoint[] points) =>
            Assert.Throws<ArgumentException>(() => new FaderCurve(new(FaderCurveKind.Custom, Points: points)));
    }

    [Fact]
    public void RejectsInvalidOptionsAndInputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaderCurve(new(MinVolume: 0.8, MaxVolume: 0.2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaderCurve(new(MaxVolume: double.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaderCurve(new(BottomDeadZone: 0.75, TopDeadZone: 0.25)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaderCurve(new(LogFloorDb: 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FaderCurve(new(FineStep: 0)));
        var curve = new FaderCurve(new());
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.ToVolume(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => curve.ToPosition(double.PositiveInfinity));
    }

    [Fact]
    public void FineStepsAdjustTheScalarInBothDirectionsAndRespectLimits()
    {
        var curve = new FaderCurve(new(FaderCurveKind.Logarithmic, MinVolume: 0.2, MaxVolume: 0.8, FineStep: 0.02));
        Assert.Equal(0.54, curve.AdjustVolume(0.5, 2), 12);
        Assert.Equal(0.48, curve.AdjustVolume(0.5, -1), 12);
        Assert.Equal(0.2, curve.AdjustVolume(0.21, -1));
        Assert.Equal(0.8, curve.AdjustVolume(0.79, 1));
    }
}
