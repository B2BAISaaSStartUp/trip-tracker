using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using TripTracker.Web.Models;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Services;

/// <summary>The C# side of the map; the JavaScript module itself is not run.</summary>
public class LeafletMapRendererTests
{
    private static readonly MapPoint[] Route = [new(49.84, 24.03), new(49.85, 24.04)];
    private static readonly MapMarker[] Markers = [new(49.84, 24.03, "Hostel", "Lodging · 2026-07-02")];

    private readonly FakeJsObject _browser = new();
    private readonly FakeJsObject _module = new();
    private readonly FakeJsObject _map = new();

    public LeafletMapRendererTests()
    {
        _browser.Returns["import"] = _module;
        _module.Returns["createMap"] = _map;
    }

    [Fact]
    public async Task Render_FirstMap_ImportsTheModuleAndPassesTheData()
    {
        await using var renderer = new LeafletMapRenderer(_browser);
        var container = new ElementReference("map");

        var map = await renderer.RenderAsync(container, Route, Markers);

        Assert.NotNull(map);
        var import = Assert.Single(_browser.Calls);
        Assert.Equal(("import", (object?)"./js/tripMap.js"), (import.Identifier, Assert.Single(import.Arguments)));
        var create = Assert.Single(_module.Calls);
        Assert.Equal("createMap", create.Identifier);
        Assert.Equal([container, Route, Markers], create.Arguments);
    }

    [Fact]
    public async Task Render_SecondMap_UsesTheImportedModule()
    {
        await using var renderer = new LeafletMapRenderer(_browser);

        await renderer.RenderAsync(default, Route, Markers);
        await renderer.RenderAsync(default, Route, Markers);

        Assert.Single(_browser.Calls);
        Assert.Equal(2, _module.Calls.Count);
    }

    [Theory]
    [InlineData("import")]
    [InlineData("createMap")]
    public async Task Render_JavaScriptFails_ReturnsNoMap(string failing)
    {
        (failing == "import" ? _browser : _module).Throws[failing] = new JSException("Leaflet could not be loaded");
        await using var renderer = new LeafletMapRenderer(_browser);

        var map = await renderer.RenderAsync(default, Route, Markers);

        Assert.Null(map);
    }

    [Fact]
    public async Task Dispose_Map_RemovesItOnceAndReleasesTheReference()
    {
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);

        await map!.DisposeAsync();
        await map.DisposeAsync();

        Assert.Equal("dispose", Assert.Single(_map.Calls).Identifier);
        Assert.Equal(1, _map.Disposals);
        Assert.Equal(0, _module.Disposals);
    }

    [Fact]
    public async Task Dispose_MapThatFailsToCleanUp_StillReleasesTheReference()
    {
        _map.Throws["dispose"] = new JSException("gone");
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);

        await map!.DisposeAsync();

        Assert.Equal(1, _map.Disposals);
    }

    [Fact]
    public async Task ShowPlace_Drawn_AsksTheMapObjectOnceWithThePlace()
    {
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);
        var place = new MapPlace(49.85, 24.04, "IMG_1.jpg", "Where the photo was taken", null);

        var shown = await map!.ShowPlaceAsync(place);

        Assert.True(shown);
        var call = Assert.Single(_map.Calls);
        Assert.Equal("showPlace", call.Identifier);
        Assert.Equal([place], call.Arguments);
        Assert.Single(_module.Calls);
    }

    [Fact]
    public async Task ShowPlace_PlaceOfAMarker_PassesItsPosition()
    {
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);
        var place = new MapPlace(49.84, 24.03, "Hostel", "Lodging · 2026-07-02", 0);

        await map!.ShowPlaceAsync(place);

        Assert.Equal(0, ((MapPlace)Assert.Single(_map.Calls).Arguments[0]!).MarkerIndex);
    }

    [Fact]
    public async Task ShowPlace_JavaScriptFails_ReturnsFalse()
    {
        _map.Throws["showPlace"] = new JSException("no popup");
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);

        var shown = await map!.ShowPlaceAsync(new MapPlace(1, 2, "a", "b", null));

        Assert.False(shown);
    }

    [Fact]
    public async Task ClearPlace_Drawn_AsksTheMapObject()
    {
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);

        await map!.ClearPlaceAsync();

        Assert.Equal("clearPlace", Assert.Single(_map.Calls).Identifier);
    }

    [Fact]
    public async Task ClearPlace_JavaScriptFails_DoesNotThrow()
    {
        _map.Throws["clearPlace"] = new JSException("gone");
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);

        await map!.ClearPlaceAsync();

        Assert.Equal("clearPlace", Assert.Single(_map.Calls).Identifier);
    }

    [Fact]
    public async Task ShowPlace_MapRemoved_AsksNothing()
    {
        await using var renderer = new LeafletMapRenderer(_browser);
        var map = await renderer.RenderAsync(default, Route, Markers);
        await map!.DisposeAsync();
        _map.Calls.Clear();

        var shown = await map.ShowPlaceAsync(new MapPlace(1, 2, "a", "b", null));
        await map.ClearPlaceAsync();

        Assert.False(shown);
        Assert.Empty(_map.Calls);
    }

    [Fact]
    public async Task Dispose_Renderer_ReleasesTheModule()
    {
        var renderer = new LeafletMapRenderer(_browser);
        await renderer.RenderAsync(default, Route, Markers);

        await renderer.DisposeAsync();

        Assert.Equal(1, _module.Disposals);
    }
}
