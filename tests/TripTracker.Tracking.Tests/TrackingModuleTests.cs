using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Tracking;
using TripTracker.Tracking.Contracts;
using TripTracker.Tracking.Persistence;
using TripTracker.Tracking.Tests.Fakes;

namespace TripTracker.Tracking.Tests;

public class TrackingModuleTests
{
    private static IConfiguration Config(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(connectionString is null
                ? []
                : new Dictionary<string, string?> { [$"ConnectionStrings:{TrackingModule.ConnectionStringName}"] = connectionString })
            .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void AddTrackingModule_WithoutConnectionString_Throws(string? connectionString)
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddTrackingModule(Config(connectionString)));

        Assert.Contains("ConnectionStrings:Tracking", error.Message);
    }

    [Fact]
    public void AddTrackingModule_RegistersTheContracts_AsOneScopedService()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddTrackingModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var tracking = scope.ServiceProvider.GetRequiredService<ITrackingService>();
        var cleanup = scope.ServiceProvider.GetRequiredService<ITrackingTripCleanup>();

        Assert.Same(tracking, cleanup);
    }

    [Fact]
    public void AddTrackingModule_RegistersADatabaseMigrator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddTrackingModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.Contains(
            scope.ServiceProvider.GetServices<IDatabaseMigrator>(),
            migrator => migrator is TrackingDatabaseMigrator);
    }

    // Integration: the whole module through DI, with an in-memory database instead of PostgreSQL.
    [Fact]
    public async Task Register_WithInMemoryDatabase_StoresTheValidPointsAndReturnsTheRoute()
    {
        var services = new ServiceCollection();
        var user = new FakeCurrentUser();
        user.SignInAs(TrackingTestBed.Owner);
        services.AddSingleton<ICurrentUser>(user);
        var databaseName = Guid.NewGuid().ToString();
        TrackingModule.Register(services, db => db.UseInMemoryDatabase(databaseName));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        var good = TrackingTestBed.Point(0);
        var request = new UploadTrackPointsRequest([good, TrackingTestBed.Point(1, latitude: 91)]);

        using (var scope = provider.CreateScope())
        {
            var uploaded = await scope.ServiceProvider.GetRequiredService<ITrackingService>()
                .UploadPointsAsync(TrackingTestBed.Trip, request, CancellationToken.None);
            Assert.True(uploaded.IsSuccess);
            Assert.Equal(1, uploaded.Value.Stored);
            Assert.Single(uploaded.Value.Rejected);
        }

        using (var scope = provider.CreateScope())
        {
            var route = await scope.ServiceProvider.GetRequiredService<ITrackingService>()
                .GetRouteAsync(TrackingTestBed.Trip, CancellationToken.None);

            Assert.Equal(good.ClientPointId, Assert.Single(route.Value).ClientPointId);
        }
    }
}
