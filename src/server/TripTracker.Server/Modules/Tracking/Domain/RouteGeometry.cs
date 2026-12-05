namespace TripTracker.Tracking.Domain;

/// <summary>Route length and Douglas-Peucker simplification on a spherical Earth.</summary>
internal static class RouteGeometry
{
    /// <summary>Mean Earth radius used for every distance in the module.</summary>
    public const double EarthRadiusMeters = 6_371_000;

    /// <summary>The simplified route never deviates from a dropped point by more than this.</summary>
    public const double SimplificationToleranceMeters = 50;

    /// <summary>A gap between two points up to this long always counts as moving.</summary>
    public static readonly TimeSpan MaxGapWithoutPause = TimeSpan.FromMinutes(10);

    /// <summary>A longer gap still counts as moving at this average speed or faster (no GPS in a metro or tunnel).</summary>
    public const double MinMovingSpeedKmh = 1;

    /// <summary>Great-circle distance between two points (haversine).</summary>
    public static double DistanceMeters((double Latitude, double Longitude) a, (double Latitude, double Longitude) b)
    {
        var dLat = ToRadians(b.Latitude - a.Latitude);
        var dLon = ToRadians(b.Longitude - a.Longitude);
        var h = (Math.Sin(dLat / 2) * Math.Sin(dLat / 2))
            + (Math.Cos(ToRadians(a.Latitude)) * Math.Cos(ToRadians(b.Latitude)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2));
        return 2 * EarthRadiusMeters * Math.Asin(Math.Sqrt(Math.Min(1, h)));
    }

    /// <summary>Sum of the distances between consecutive points; 0 for fewer than two points.</summary>
    public static double LengthMeters(IReadOnlyList<(double Latitude, double Longitude)> points)
    {
        var total = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            total += DistanceMeters(points[i - 1], points[i]);
        }

        return total;
    }

    /// <summary>
    /// Time on the move: the sum of the gaps between consecutive points, leaving out pauses. A point is recorded
    /// every 50 m, so a long gap means the phone stood still (a pause) or lost GPS while moving (a metro). A gap
    /// counts when it is at most <see cref="MaxGapWithoutPause"/>, or when the distance covered in it gives at
    /// least <see cref="MinMovingSpeedKmh"/>. Points must be in recording order. Lost network does not matter:
    /// points keep the time they were recorded.
    /// </summary>
    public static TimeSpan MovingTime(IReadOnlyList<(double Latitude, double Longitude, DateTimeOffset RecordedAt)> points)
    {
        var total = TimeSpan.Zero;
        for (var i = 1; i < points.Count; i++)
        {
            var gap = points[i].RecordedAt - points[i - 1].RecordedAt;
            if (gap <= TimeSpan.Zero)
            {
                continue;
            }

            if (gap <= MaxGapWithoutPause)
            {
                total += gap;
                continue;
            }

            var meters = DistanceMeters(
                (points[i - 1].Latitude, points[i - 1].Longitude),
                (points[i].Latitude, points[i].Longitude));
            var speedKmh = meters / 1000 / gap.TotalHours;
            if (speedKmh >= MinMovingSpeedKmh)
            {
                total += gap;
            }
        }

        return total;
    }

    /// <summary>
    /// Douglas-Peucker: returns, for each point, whether the simplified route keeps it. The first and the last points
    /// are always kept; a point is kept when it lies more than <paramref name="toleranceMeters"/> from the segment
    /// between the kept points around it. Works with a loop of splits instead of recursion, so a long route cannot
    /// overflow the stack.
    /// </summary>
    public static bool[] Simplify(IReadOnlyList<(double Latitude, double Longitude)> points, double toleranceMeters)
    {
        var keep = new bool[points.Count];
        if (points.Count == 0)
        {
            return keep;
        }

        keep[0] = true;
        keep[^1] = true;

        var projected = Project(points);
        var pending = new Stack<(int Start, int End)>();
        pending.Push((0, points.Count - 1));

        while (pending.Count > 0)
        {
            var (start, end) = pending.Pop();
            var farthest = -1;
            var farthestDistance = toleranceMeters;
            for (var i = start + 1; i < end; i++)
            {
                var distance = DistanceToSegment(projected[i], projected[start], projected[end]);
                if (distance > farthestDistance)
                {
                    farthest = i;
                    farthestDistance = distance;
                }
            }

            if (farthest < 0)
            {
                continue;
            }

            keep[farthest] = true;
            pending.Push((start, farthest));
            pending.Push((farthest, end));
        }

        return keep;
    }

    /// <summary>Distance from <paramref name="point"/> to the segment between <paramref name="a"/> and <paramref name="b"/>.</summary>
    public static double DistanceToSegmentMeters(
        (double Latitude, double Longitude) point,
        (double Latitude, double Longitude) a,
        (double Latitude, double Longitude) b)
    {
        var projected = Project([point, a, b]);
        return DistanceToSegment(projected[0], projected[1], projected[2]);
    }

    /// <summary>
    /// Flat x/y in meters around the route's mean latitude (equirectangular projection). Exact enough for the
    /// tolerance on a trip-sized area; longitudes are unwrapped, so a route across the 180th meridian works too.
    /// </summary>
    private static (double X, double Y)[] Project(IReadOnlyList<(double Latitude, double Longitude)> points)
    {
        var meanLatitude = points.Average(p => p.Latitude);
        var xScale = EarthRadiusMeters * Math.Cos(ToRadians(meanLatitude));
        var origin = points[0];

        var result = new (double X, double Y)[points.Count];
        for (var i = 0; i < points.Count; i++)
        {
            var dLon = points[i].Longitude - origin.Longitude;
            if (dLon > 180)
            {
                dLon -= 360;
            }
            else if (dLon < -180)
            {
                dLon += 360;
            }

            result[i] = (xScale * ToRadians(dLon), EarthRadiusMeters * ToRadians(points[i].Latitude - origin.Latitude));
        }

        return result;
    }

    private static double DistanceToSegment((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var lengthSquared = (dx * dx) + (dy * dy);
        if (lengthSquared == 0)
        {
            return Math.Sqrt(((p.X - a.X) * (p.X - a.X)) + ((p.Y - a.Y) * (p.Y - a.Y)));
        }

        // Where the perpendicular from p meets the segment, clamped to its ends.
        var t = Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / lengthSquared, 0, 1);
        var closestX = a.X + (t * dx);
        var closestY = a.Y + (t * dy);
        return Math.Sqrt(((p.X - closestX) * (p.X - closestX)) + ((p.Y - closestY) * (p.Y - closestY)));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
