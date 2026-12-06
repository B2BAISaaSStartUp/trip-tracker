using System.Globalization;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Web.Models;

/// <summary>How values are written on screen. The UI is English, so nothing follows the browser's language.</summary>
public static class DisplayText
{
    /// <summary>A date such as <c>1 Jul 2026</c>.</summary>
    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>The day of a moment in UTC, such as <c>1 Jul 2026</c>, so that it does not depend on the time zone.</summary>
    public static string Date(DateTimeOffset moment) => Date(DateOnly.FromDateTime(moment.UtcDateTime));

    /// <summary>A count with thousands separators, such as <c>1,234</c>.</summary>
    public static string Count(long count) => count.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>
    /// A size in bytes such as <c>512 B</c>, <c>1.5 KB</c>, <c>12.3 MB</c> or <c>4.0 GB</c>, with 1024 bytes to a
    /// kilobyte. The unit moves up when rounding would show 1024 of the smaller one.
    /// </summary>
    public static string Bytes(long bytes)
    {
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{Math.Max(bytes, 0)} B");
        }

        string[] units = ["KB", "MB", "GB", "TB"];
        double value = bytes;
        var unit = -1;
        do
        {
            value /= 1024;
            unit++;
        }
        while (Math.Round(value, 1) >= 1024 && unit < units.Length - 1);

        return string.Create(CultureInfo.InvariantCulture, $"{value:0.0} {units[unit]}");
    }

    /// <summary>The first 8 characters of an id, enough to tell ids apart on screen. The full id belongs in a title.</summary>
    public static string ShortId(Guid id) => id.ToString("D", CultureInfo.InvariantCulture)[..8];

    /// <summary>How many days a trip lasts, both its first and last day included.</summary>
    public static string Days(DateOnly start, DateOnly end)
    {
        var days = end.DayNumber - start.DayNumber + 1;
        return days == 1 ? "1 day" : string.Create(CultureInfo.InvariantCulture, $"{days} days");
    }

    /// <summary>A route length such as <c>12.35 km</c>.</summary>
    public static string Distance(double kilometers) => string.Create(CultureInfo.InvariantCulture, $"{kilometers:0.00} km");

    /// <summary>
    /// A recorded time such as <c>2 d 3 h</c>, <c>1 h 35 min</c>, <c>12 min</c> or <c>under 1 min</c>, worded like the
    /// mobile app.
    /// </summary>
    public static string RecordedTime(long seconds)
    {
        var total = seconds / 60;
        if (total < 1)
        {
            return "under 1 min";
        }

        var days = total / (24 * 60);
        var hours = total % (24 * 60) / 60;
        var minutes = total % 60;
        if (days > 0)
        {
            return hours == 0
                ? string.Create(CultureInfo.InvariantCulture, $"{days} d")
                : string.Create(CultureInfo.InvariantCulture, $"{days} d {hours} h");
        }

        if (hours == 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{minutes} min");
        }

        return minutes == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours} h")
            : string.Create(CultureInfo.InvariantCulture, $"{hours} h {minutes} min");
    }

    /// <summary>What is said about a marker besides its name: its category and the day it was visited.</summary>
    public static string MarkerDetails(MarkerCategory category, DateOnly? visitDate) =>
        $"{category} · {VisitDate(visitDate)}";

    /// <summary>A visit date as <c>yyyy-MM-dd</c>, as the API writes it.</summary>
    public static string VisitDate(DateOnly? date) =>
        date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "no visit date";

    /// <summary>The name of an access level (FR-19).</summary>
    public static string Access(TripAccessLevel level) => level switch
    {
        TripAccessLevel.Private => "Private",
        TripAccessLevel.ByLink => "By link",
        TripAccessLevel.Public => "Public",
        _ => "Unknown",
    };
}
