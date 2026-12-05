using System.Globalization;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Web.Models;

/// <summary>How values are written on screen. The UI is English, so nothing follows the browser's language.</summary>
public static class DisplayText
{
    /// <summary>A date such as <c>1 Jul 2026</c>.</summary>
    public static string Date(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>How many days a trip lasts, both its first and last day included.</summary>
    public static string Days(DateOnly start, DateOnly end)
    {
        var days = end.DayNumber - start.DayNumber + 1;
        return days == 1 ? "1 day" : string.Create(CultureInfo.InvariantCulture, $"{days} days");
    }

    /// <summary>The name of an access level (FR-19).</summary>
    public static string Access(TripAccessLevel level) => level switch
    {
        TripAccessLevel.Private => "Private",
        TripAccessLevel.ByLink => "By link",
        TripAccessLevel.Public => "Public",
        _ => "Unknown",
    };
}
