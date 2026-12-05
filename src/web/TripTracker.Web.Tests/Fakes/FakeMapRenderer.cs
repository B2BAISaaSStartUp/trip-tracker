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

    public async ValueTask<IAsyncDisposable?> RenderAsync(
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

internal sealed class FakeMap : IAsyncDisposable
{
    public FakeMap(IReadOnlyList<MapPoint> route, IReadOnlyList<MapMarker> markers)
    {
        Route = route;
        Markers = markers;
    }

    public IReadOnlyList<MapPoint> Route { get; }

    public IReadOnlyList<MapMarker> Markers { get; }

    public int Disposals { get; private set; }

    public ValueTask DisposeAsync()
    {
        Disposals++;
        return ValueTask.CompletedTask;
    }
}
