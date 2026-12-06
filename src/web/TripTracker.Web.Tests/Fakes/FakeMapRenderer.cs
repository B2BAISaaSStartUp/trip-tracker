using Microsoft.AspNetCore.Components;
using TripTracker.Web.Models;
using TripTracker.Web.Services;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>Records what it was asked to draw instead of drawing it.</summary>
internal sealed class FakeMapRenderer : IMapRenderer
{
    /// <summary>Every map asked for, in order.</summary>
    public List<FakeMap> Maps { get; } = [];

    /// <summary>When true, no map can be drawn.</summary>
    public bool Fails { get; set; }

    /// <summary>Drawing finishes only when this task does.</summary>
    public Task Drawing { get; set; } = Task.CompletedTask;

    public async ValueTask<IMapView?> RenderAsync(
        ElementReference container,
        IReadOnlyList<MapPoint> route,
        IReadOnlyList<MapMarker> markers)
    {
        var map = new FakeMap(route, markers);
        Maps.Add(map);
        await Drawing;
        return Fails ? null : map;
    }
}

internal sealed class FakeMap : IMapView
{
    public FakeMap(IReadOnlyList<MapPoint> route, IReadOnlyList<MapMarker> markers)
    {
        Route = route;
        Markers = markers;
    }

    public IReadOnlyList<MapPoint> Route { get; }

    public IReadOnlyList<MapMarker> Markers { get; }

    public int Disposals { get; private set; }

    /// <summary>Every place the map was asked to show, in order.</summary>
    public List<MapPlace> Places { get; } = [];

    /// <summary>How many times the temporary marker was asked to go.</summary>
    public int PlaceClears { get; private set; }

    /// <summary>When false, the map cannot show a place.</summary>
    public bool CanShowPlaces { get; set; } = true;

    public ValueTask<bool> ShowPlaceAsync(MapPlace place)
    {
        Places.Add(place);
        return ValueTask.FromResult(CanShowPlaces);
    }

    public ValueTask ClearPlaceAsync()
    {
        PlaceClears++;
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
