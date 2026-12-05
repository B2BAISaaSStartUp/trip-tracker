using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;
using TripTracker.Trips.Persistence;
using TripTracker.Trips.Tests.Fakes;

namespace TripTracker.Trips.Tests;

public class TripsModuleTests
{
    private static IConfiguration Config(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(connectionString is null
                ? []
                : new Dictionary<string, string?> { [$"ConnectionStrings:{TripsModule.ConnectionStringName}"] = connectionString })
            .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void AddTripsModule_WithoutConnectionString_Throws(string? connectionString)
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddTripsModule(Config(connectionString)));

        Assert.Contains("ConnectionStrings:Trips", error.Message);
    }

    [Fact]
    public void AddTripsModule_RegistersTheContracts()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddTripsModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ITripService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ITripAccess>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ITripModeration>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ITripModerationQuery>());
    }

    [Fact]
    public void AddTripsModule_RegistersADatabaseMigrator()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        services.AddTripsModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.Contains(
            scope.ServiceProvider.GetServices<IDatabaseMigrator>(),
            migrator => migrator is TripsDatabaseMigrator);
    }

    [Fact]
    public void AddTripsModule_KeepsTheMigrationHistoryInTheTripsSchema()
    {
        var services = new ServiceCollection();
        services.AddTripsModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TripsDbContext>();

        // Generated from the migrations alone: the database is not opened.
        var script = db.GetService<IMigrator>().GenerateScript();

        Assert.Contains("CREATE TABLE trips.trips", script);
        Assert.Contains("INSERT INTO trips.__ef_migrations_history", script);
    }

    // Integration: the whole module through DI, with an in-memory database instead of PostgreSQL.
    [Fact]
    public async Task Register_WithInMemoryDatabase_KeepsATripBetweenRequests()
    {
        var services = new ServiceCollection();
        var user = new FakeCurrentUser();
        user.SignInAs(TripsTestBed.Owner);
        services.AddSingleton<ICurrentUser>(user);
        var databaseName = Guid.NewGuid().ToString();
        TripsModule.Register(services, db => db.UseInMemoryDatabase(databaseName));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        Guid id;
        using (var scope = provider.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<ITripService>().CreateAsync(
                new CreateTripRequest("Alps", null, TripsTestBed.Start, TripsTestBed.End),
                CancellationToken.None);
            id = created.Value.Id;
        }

        using (var scope = provider.CreateScope())
        {
            var found = await scope.ServiceProvider.GetRequiredService<ITripService>()
                .GetAsync(id, CancellationToken.None);

            Assert.Equal("Alps", found.Value.Title);
        }
    }
}
