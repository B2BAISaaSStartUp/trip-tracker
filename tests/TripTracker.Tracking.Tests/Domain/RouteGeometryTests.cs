using TripTracker.Tracking.Domain;

namespace TripTracker.Tracking.Tests.Domain;

/// <summary>Douglas-Peucker simplification (tolerance 50 m) and route length.</summary>
public class RouteGeometryTests
{
    private const double Tolerance = RouteGeometry.SimplificationToleranceMeters;

    // Meters per degree of latitude on the sphere used by RouteGeometry.
    private const double MetersPerDegree = RouteGeometry.EarthRadiusMeters * Math.PI / 180;

    private static readonly (double Latitude, double Longitude) Origin = (50.45, 30.52);

    /// <summary>A point <paramref name="east"/> and <paramref name="north"/> meters away from <see cref="Origin"/>.</summary>
    private static (double Latitude, double Longitude) At(double east, double north) =>
        (Origin.Latitude + (north / MetersPerDegree),
         Origin.Longitude + (east / (MetersPerDegree * Math.Cos(Origin.Latitude * Math.PI / 180))));

    [Fact]
    public void Simplify_NoPoints_ReturnsEmpty()
    {
        Assert.Empty(RouteGeometry.Simplify([], Tolerance));
    }

    [Fact]
    public void Simplify_OneOrTwoPoints_KeepsThemAll()
    {
        Assert.Equal(new[] { true }, RouteGeometry.Simplify([At(0, 0)], Tolerance));
        Assert.Equal(new[] { true, true }, RouteGeometry.Simplify([At(0, 0), At(500, 0)], Tolerance));
    }

    [Fact]
    public void Simplify_StraightLine_KeepsOnlyTheEnds()
    {
        var line = Enumerable.Range(0, 11).Select(i => At(i * 100, 0)).ToList();

        var keep = RouteGeometry.Simplify(line, Tolerance);

        Assert.True(keep[0]);
        Assert.True(keep[^1]);
        Assert.Equal(2, keep.Count(k => k));
    }

    [Fact]
    public void Simplify_SmallWobble_IsDropped()
    {
        // GPS noise: 20 m off a 1 km straight walk.
        var route = new[] { At(0, 0), At(500, 20), At(1000, 0) };

        Assert.Equal(new[] { true, false, true }, RouteGeometry.Simplify(route, Tolerance));
    }

    [Fact]
    public void Simplify_RealTurn_IsKept()
    {
        // A corner 100 m off the line between the ends.
        var route = new[] { At(0, 0), At(500, 100), At(1000, 0) };

        Assert.Equal(new[] { true, true, true }, RouteGeometry.Simplify(route, Tolerance));
    }

    [Fact]
    public void Simplify_LShape_KeepsTheCornerAndDropsPointsAlongTheLegs()
    {
        var route = new[] { At(0, 0), At(250, 0), At(500, 0), At(500, 250), At(500, 500) };

        Assert.Equal(new[] { true, false, true, false, true }, RouteGeometry.Simplify(route, Tolerance));
    }

    [Fact]
    public void Simplify_LoopBackToTheStart_KeepsTheFarPoint()
    {
        // First and last points are the same, so the "line" between them is a single point.
        var route = new[] { At(0, 0), At(300, 0), At(300, 300), At(0, 0) };

        var keep = RouteGeometry.Simplify(route, Tolerance);

        Assert.True(keep[0]);
        Assert.True(keep[^1]);
        Assert.Contains(true, keep[1..^1]);
    }

    [Fact]
    public void Simplify_RepeatedPoint_DoesNotFail()
    {
        var route = new[] { At(0, 0), At(0, 0), At(0, 0) };

        Assert.Equal(new[] { true, false, true }, RouteGeometry.Simplify(route, Tolerance));
    }

    // The defining guarantee: every dropped point is within 50 m of the simplified line.
    [Fact]
    public void Simplify_EveryDroppedPointStaysWithinTheTolerance()
    {
        var random = new Random(42);
        var route = Enumerable.Range(0, 300)
            .Select(i => At((i * 30) + random.Next(-40, 40), (Math.Sin(i / 15.0) * 400) + random.Next(-40, 40)))
            .ToList();

        var keep = RouteGeometry.Simplify(route, Tolerance);

        var kept = Enumerable.Range(0, route.Count).Where(i => keep[i]).ToList();
        Assert.True(kept.Count < route.Count, "Expected the noisy route to get shorter.");
        for (var k = 0; k < kept.Count - 1; k++)
        {
            for (var i = kept[k] + 1; i < kept[k + 1]; i++)
            {
                var deviation = RouteGeometry.DistanceToSegmentMeters(route[i], route[kept[k]], route[kept[k + 1]]);
                Assert.True(deviation <= Tolerance + 0.01, $"Point {i} is {deviation:F1} m off the simplified line.");
            }
        }
    }

    [Fact]
    public void Simplify_Zigzag_KeepsEveryCorner()
    {
        // Corners 1 km high, 100 m apart: even the steepest possible segment between kept points passes about
        // 190 m from the corners it skips, so every corner must stay. Also the deepest split for a recursive version.
        var route = Enumerable.Range(0, 5_000).Select(i => At(i * 100, i % 2 == 0 ? 0 : 1000)).ToList();

        var keep = RouteGeometry.Simplify(route, Tolerance);

        Assert.All(keep, Assert.True);
    }

    [Fact]
    public void DistanceMeters_OneHundredthOfADegreeNorth_IsAbout1112Meters()
    {
        var meters = RouteGeometry.DistanceMeters((50.0, 30.0), (50.01, 30.0));

        Assert.Equal(1112, meters, precision: 0);
    }

    [Fact]
    public void DistanceMeters_KyivToLviv_IsAbout468Kilometers()
    {
        var meters = RouteGeometry.DistanceMeters((50.4501, 30.5234), (49.8397, 24.0297));

        Assert.InRange(meters / 1000, 465, 471);
    }

    [Fact]
    public void LengthMeters_SumsTheLegs()
    {
        var route = new[] { At(0, 0), At(300, 0), At(300, 400) };

        Assert.Equal(700, RouteGeometry.LengthMeters(route), precision: 0);
    }

    [Fact]
    public void LengthMeters_FewerThanTwoPoints_IsZero()
    {
        Assert.Equal(0, RouteGeometry.LengthMeters([]));
        Assert.Equal(0, RouteGeometry.LengthMeters([At(0, 0)]));
    }
}
