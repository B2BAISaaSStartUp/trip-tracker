using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.Web.Models;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Models;

/// <summary>Where a photo is shown on the map.</summary>
public class PhotoPlacesTests
{
    private static readonly MarkerDto Hostel = TestTrips.Marker("Hostel", MarkerCategory.Lodging, new DateOnly(2026, 7, 2));
    private static readonly MarkerDto Cafe = TestTrips.Marker("Cafe", MarkerCategory.Food, null) with { Latitude = 49.9, Longitude = 24.1 };

    [Fact]
    public void Find_PhotoWithCoordinates_IsWhereItWasTakenWithNoMarker()
    {
        var photo = TestPhotos.Photo("IMG_1.jpg", latitude: 49.84, longitude: 24.03);

        var place = PhotoPlaces.Find(photo, []);

        Assert.Equal(new MapPlace(49.84, 24.03, "IMG_1.jpg", "Where the photo was taken", null), place);
    }

    [Fact]
    public void Find_PhotoWithCoordinatesAndAMarker_PrefersTheCoordinates()
    {
        var photo = TestPhotos.Photo("IMG_1.jpg", Cafe.Id, latitude: 50.1, longitude: 24.5);

        var place = PhotoPlaces.Find(photo, [Hostel, Cafe]);

        Assert.Equal(new MapPlace(50.1, 24.5, "IMG_1.jpg", "Where the photo was taken", null), place);
    }

    [Fact]
    public void Find_PhotoOfAMarker_IsTheMarkerAtItsPositionInTheList()
    {
        var photo = TestPhotos.Photo("IMG_2.jpg", Cafe.Id);

        var place = PhotoPlaces.Find(photo, [Hostel, Cafe]);

        Assert.Equal(new MapPlace(49.9, 24.1, "Cafe", "Food · no visit date", 1), place);
    }

    [Fact]
    public void Find_PhotoOfAMarkerWithAVisitDate_NamesTheDate()
    {
        var place = PhotoPlaces.Find(TestPhotos.Photo(markerId: Hostel.Id), [Hostel]);

        Assert.Equal("Lodging · 2026-07-02", place!.Details);
        Assert.Equal(0, place.MarkerIndex);
    }

    [Fact]
    public void Find_MarkerIsNotAmongTheMarkers_HasNoPlace()
    {
        // For example because the markers could not be loaded.
        Assert.Null(PhotoPlaces.Find(TestPhotos.Photo(markerId: Cafe.Id), []));
        Assert.Null(PhotoPlaces.Find(TestPhotos.Photo(markerId: Cafe.Id), [Hostel]));
    }

    [Fact]
    public void Find_NoCoordinatesAndNoMarker_HasNoPlace()
    {
        Assert.Null(PhotoPlaces.Find(TestPhotos.Photo(), [Hostel, Cafe]));
    }

    [Fact]
    public void Find_OnlyOneCoordinate_IsNotAPosition()
    {
        var photo = TestPhotos.Photo(latitude: 49.84) with { Longitude = null };

        Assert.Null(PhotoPlaces.Find(photo, []));
    }

    [Theory]
    [InlineData(91, 24)]
    [InlineData(-90.5, 24)]
    [InlineData(49, 181)]
    [InlineData(49, -180.1)]
    [InlineData(double.NaN, 24)]
    [InlineData(49, double.PositiveInfinity)]
    public void Find_CoordinatesOutsideTheGlobe_AreIgnoredInFavourOfTheMarker(double latitude, double longitude)
    {
        var photo = TestPhotos.Photo(markerId: Hostel.Id, latitude: latitude, longitude: longitude);

        var place = PhotoPlaces.Find(photo, [Hostel]);

        Assert.Equal("Hostel", place!.Title);
        Assert.Equal(0, place.MarkerIndex);
    }

    [Theory]
    [InlineData(90, 180)]
    [InlineData(-90, -180)]
    [InlineData(0, 0)]
    public void Find_CoordinatesAtTheEdges_AreValid(double latitude, double longitude)
    {
        var place = PhotoPlaces.Find(TestPhotos.Photo(latitude: latitude, longitude: longitude), []);

        Assert.Equal((latitude, longitude), (place!.Latitude, place.Longitude));
    }
}
