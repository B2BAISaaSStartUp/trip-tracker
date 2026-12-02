using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TripTracker.Api.Hosting;
using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Api.Tests.Hosting;

public class DatabaseMigrationServiceTests
{
    private static IConfiguration Config(string? migrateOnStartup)
    {
        var values = new Dictionary<string, string?>();
        if (migrateOnStartup is not null)
        {
            values[$"{DatabaseOptions.SectionName}:MigrateOnStartup"] = migrateOnStartup;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static ServiceProvider Build(string? migrateOnStartup, params IDatabaseMigrator[] migrators)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDatabaseMigration(Config(migrateOnStartup));
        foreach (var migrator in migrators)
        {
            services.AddSingleton(migrator);
        }

        return services.BuildServiceProvider(validateScopes: true);
    }

    private static Task Start(ServiceProvider provider) =>
        provider.GetServices<IHostedService>().OfType<DatabaseMigrationService>().Single()
            .StartAsync(CancellationToken.None);

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public async Task Start_WhenMigrateOnStartupIsOffOrMissing_TouchesNoDatabase(string? setting)
    {
        var log = new List<string>();
        using var provider = Build(setting, new RecordingMigrator("identity", log));

        await Start(provider);

        Assert.Empty(log);
    }

    [Fact]
    public async Task Start_WhenMigrateOnStartupIsOn_RunsEveryModuleInRegistrationOrder()
    {
        var log = new List<string>();
        using var provider = Build(
            "true",
            new RecordingMigrator("identity", log),
            new RecordingMigrator("photos", log),
            new RecordingMigrator("profile", log));

        await Start(provider);

        Assert.Equal(["identity", "photos", "profile"], log);
    }

    [Fact]
    public async Task Start_WhenOneModuleFails_StopsAndRethrows()
    {
        var log = new List<string>();
        using var provider = Build(
            "true",
            new RecordingMigrator("identity", log),
            new RecordingMigrator("photos", log, fail: true),
            new RecordingMigrator("profile", log));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Start(provider));

        Assert.Contains("photos", error.Message);
        Assert.Equal(["identity", "photos"], log);
    }

    [Fact]
    public void AddDatabaseMigration_RegistersTheServiceAsAHostedService()
    {
        using var provider = Build("true");

        Assert.Single(provider.GetServices<IHostedService>().OfType<DatabaseMigrationService>());
    }

    private sealed class RecordingMigrator : IDatabaseMigrator
    {
        private readonly List<string> _log;
        private readonly bool _fail;

        public RecordingMigrator(string name, List<string> log, bool fail = false)
        {
            Name = name;
            _log = log;
            _fail = fail;
        }

        public string Name { get; }

        public Task MigrateAsync(CancellationToken cancellationToken)
        {
            _log.Add(Name);
            return _fail ? throw new InvalidOperationException($"{Name} failed.") : Task.CompletedTask;
        }
    }
}
