using System.Text.Json.Serialization;

namespace TripTracker.SharedKernel.TripTracker.Markers;

/// <summary>
/// What kind of place a marker points at (FR-14). Sent and stored as its name, so clients send
/// <c>"Lodging"</c>, <c>"Food"</c>, <c>"Landmark"</c>, <c>"Nature"</c> or <c>"Other"</c>; any other name is rejected with 400.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MarkerCategory
{
    /// <summary>Anything that fits no other category.</summary>
    Other = 0,

    /// <summary>A hotel, hostel, apartment or campsite.</summary>
    Lodging = 1,

    /// <summary>A restaurant, cafe or bar.</summary>
    Food = 2,

    /// <summary>A sight, museum or monument.</summary>
    Landmark = 3,

    /// <summary>A viewpoint, beach, park or trail.</summary>
    Nature = 4,
}
