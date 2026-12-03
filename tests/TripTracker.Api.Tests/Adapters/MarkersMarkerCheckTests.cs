using CSharpFunctionalExtensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Api.Adapters;
using TripTracker.Api.Hooks;
using TripTracker.Markers;
using TripTracker.Markers.Contracts;
using TripTracker.Photos;
using TripTracker.Photos.Contracts;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Api.Tests.Adapters;

public class MarkersMarkerCheckTests
{
    private static readonly Guid Trip = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid OtherTrip = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Marker = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private readonly FakeMarkers _markers = new();

    private MarkersMarkerCheck Check()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IMarkerService>(_markers);
        return new MarkersMarkerCheck(services.BuildServiceProvider());
    }

    [Fact]
    public async Task Exists_WhenTheTripHasTheMarker_IsTrue_AndAsksForThatTrip()
    {
        _markers.Add(Trip, Marker);

        var result = await Check().ExistsOnTripAsync(Trip, Marker, CancellationToken.None);

        Assert.True(result.Value);
        Assert.Equal(Trip, Assert.Single(_markers.ListedTrips));
    }

    [Fact]
    public async Task Exists_WhenTheMarkerIsOnAnotherTrip_IsFalse()
    {
        _markers.Add(OtherTrip, Marker);

        var result = await Check().ExistsOnTripAsync(Trip, Marker, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
    }

    [Fact]
    public async Task Exists_WhenTheMarkerIsUnknown_IsFalse()
    {
        _markers.Add(Trip, Guid.NewGuid());

        var result = await Check().ExistsOnTripAsync(Trip, Marker, CancellationToken.None);

        Assert.False(result.Value);
    }

    [Fact]
    public async Task Exists_PassesTheErrorOn()
    {
        var error = Error.Failure("marker.lookup.failed", "The markers could not be read");
        _markers.Failure = error;

        var result = await Check().ExistsOnTripAsync(Trip, Marker, CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    // Deleting a marker runs a hook that uses the photo service, which uses the marker check, which needs the marker
    // service. Built with a constructor dependency, this loop makes the container refuse to build the marker service.
    [Fact]
    public void MarkerPhotoAndHookWiring_HasNoDependencyLoop()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Markers"] = "Host=localhost;Database=offline",
                ["ConnectionStrings:Photos"] = "Host=localhost;Database=offline",
                ["Photos:Storage:Endpoint"] = "http://localhost:9000",
                ["Photos:Storage:AccessKey"] = "test-access-key",
                ["Photos:Storage:SecretKey"] = "test-secret-key",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUser, SignedOutUser>();
        services.AddMarkersModule(configuration);
        services.AddPhotosModule(configuration);
        services.AddScoped<IMarkerCheck, MarkersMarkerCheck>();
        services.AddScoped<IMarkerDeletionHook, PhotoMarkerDeletionHook>();

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IMarkerService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IPhotoService>());
    }

    private sealed class SignedOutUser : ICurrentUser
    {
        public bool IsAuthenticated => false;

        public Guid UserId => throw new InvalidOperationException("Not signed in.");
    }

    /// <summary>Only the listing is available.</summary>
    private sealed class FakeMarkers : IMarkerService
    {
        private readonly List<MarkerDto> _all = [];

        public Error? Failure { get; set; }

        public List<Guid> ListedTrips { get; } = [];

        public void Add(Guid tripId, Guid markerId) =>
            _all.Add(new MarkerDto(
                markerId,
                tripId,
                "Title",
                null,
                default,
                0,
                0,
                DateOnly.FromDateTime(DateTimeOffset.UnixEpoch.DateTime),
                DateTimeOffset.UnixEpoch,
                DateTimeOffset.UnixEpoch));

        public Task<Result<IReadOnlyList<MarkerDto>, Error>> ListAsync(Guid tripId, CancellationToken ct)
        {
            ListedTrips.Add(tripId);

            if (Failure is { } failure)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<MarkerDto>, Error>(failure));
            }

            IReadOnlyList<MarkerDto> onTrip = _all.Where(marker => marker.TripId == tripId).ToList();
            return Task.FromResult(Result.Success<IReadOnlyList<MarkerDto>, Error>(onTrip));
        }

        public Task<Result<MarkerDto, Error>> CreateAsync(Guid tripId, CreateMarkerRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<MarkerDto, Error>> UpdateAsync(
            Guid tripId,
            Guid markerId,
            UpdateMarkerRequest request,
            CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, Guid markerId, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
