using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using TripTracker.Web.Models;

namespace TripTracker.Web.Services;

/// <summary>
/// <see cref="IMapRenderer"/> with Leaflet and OpenStreetMap tiles, through the module <c>wwwroot/js/tripMap.js</c>.
/// The module and the library are loaded when the first map is drawn.
/// </summary>
public sealed class LeafletMapRenderer : IMapRenderer, IAsyncDisposable
{
    private const string ModulePath = "./js/tripMap.js";

    private readonly IJSRuntime _js;
    private IJSObjectReference? _module;

    /// <summary>Creates the renderer.</summary>
    public LeafletMapRenderer(IJSRuntime js)
    {
        _js = js;
    }

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable?> RenderAsync(
        ElementReference container,
        IReadOnlyList<MapPoint> route,
        IReadOnlyList<MapMarker> markers)
    {
        try
        {
            _module ??= await _js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            return new DrawnMap(await _module.InvokeAsync<IJSObjectReference>("createMap", container, route, markers));
        }
        catch (JSException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is { } module)
        {
            _module = null;
            await module.DisposeAsync();
        }
    }

    private sealed class DrawnMap : IAsyncDisposable
    {
        private IJSObjectReference? _map;

        public DrawnMap(IJSObjectReference map)
        {
            _map = map;
        }

        public async ValueTask DisposeAsync()
        {
            if (_map is not { } map)
            {
                return;
            }

            _map = null;
            try
            {
                await map.InvokeVoidAsync("dispose");
            }
            catch (JSException)
            {
                // The map could not clean up after itself; the reference to it is still released below.
            }

            await map.DisposeAsync();
        }
    }
}
