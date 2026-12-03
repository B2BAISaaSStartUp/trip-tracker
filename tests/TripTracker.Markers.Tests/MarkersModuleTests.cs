using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Markers.Contracts;
using TripTracker.Markers.Persistence;
using TripTracker.Markers.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Markers;

namespace TripTracker.Markers.Tests;

public class MarkersModuleTests
{
    private static IConfiguration Config(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(connectionString is null
                ? []
                : new Dictionary<string, string?> { [$"ConnectionStrings:{MarkersModule.ConnectionStringName}"] = connectionString })
            .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void AddMarkersModule_WithoutConnectionString_Throws(string? connectionString)
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddMarkersModule(Config(connectionString)));

        Assert.Contains("ConnectionStrings:Markers", error.Message);
    }

    [Fact]
    public void AddMarkersModule_RegistersTheContracts_AsOneScopedService()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddMarkersModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var markers = scope.ServiceProvider.GetRequiredService<IMarkerService>();
        var cleanup = scope.ServiceProvider.GetRequiredService<IMarkerTripCleanup>();

        Assert.Same(markers, cleanup);
    }

    [Fact]
    public void AddMarkersModule_RegistersADatabaseMigrator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddMarkersModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.Contains(
            scope.ServiceProvider.GetServices<IDatabaseMigrator>(),
            migrator => migrator is MarkersDatabaseMigrator);
    }

    // Integration: the whole module through DI, with an in-memory database instead of PostgreSQL.
    [Fact]
    public async Task Register_WithInMemoryDatabase_CreatesAndListsAMarkerThroughDi()
    {
        var services = new ServiceCollection();
        var user = new FakeCurrentUser();
        user.SignInAs(MarkersTestBed.Owner);
        services.AddSingleton<ICurrentUser>(user);
        var databaseName = Guid.NewGuid().ToString();
        MarkersModule.Register(services, db => db.UseInMemoryDatabase(databaseName));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        var request = new CreateMarkerRequest(
            "Old Town",
            null,
            MarkerCategory.Landmark,
            50.45,
            30.52,
            new DateOnly(2026, 7, 14));

        Guid createdId;
        using (var scope = provider.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<IMarkerService>()
                .CreateAsync(MarkersTestBed.Trip, request, CancellationToken.None);
            Assert.True(created.IsSuccess);
            createdId = created.Value.Id;
        }

        using (var scope = provider.CreateScope())
        {
            var listed = await scope.ServiceProvider.GetRequiredService<IMarkerService>()
                .ListAsync(MarkersTestBed.Trip, CancellationToken.None);

            var marker = Assert.Single(listed.Value);
            Assert.Equal(createdId, marker.Id);
            Assert.Equal(MarkerCategory.Landmark, marker.Category);
            Assert.Equal(new DateOnly(2026, 7, 14), marker.VisitDate);
        }
    }
}
