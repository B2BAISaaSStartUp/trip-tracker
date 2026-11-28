using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Administration.Contracts;
using TripTracker.Administration.Tests.Fakes;
using TripTracker.Identity.Contracts;
using TripTracker.Trips.Contracts;

namespace TripTracker.Administration.Tests;

public class AdministrationModuleTests
{
    private static IConfiguration EmptyConfiguration() => new ConfigurationBuilder().Build();

    [Fact]
    public void AddAdministrationModule_WithoutAnySettings_RegistersOnlyTheService()
    {
        var services = new ServiceCollection();

        var returned = services.AddAdministrationModule(EmptyConfiguration());

        Assert.Same(services, returned);
        var registration = Assert.Single(services);
        Assert.Equal(typeof(IAdminService), registration.ServiceType);
        Assert.Equal(ServiceLifetime.Scoped, registration.Lifetime);
    }

    [Fact]
    public void AddAdministrationModule_WithWhatTheHostOwes_ResolvesTheService()
    {
        var services = new ServiceCollection();
        services.AddScoped<IUserDirectory, FakeUserDirectory>();
        services.AddScoped<IUserManagement, FakeUserManagement>();
        services.AddScoped<ITripModerationQuery, FakeTripModerationQuery>();
        services.AddScoped<ITripModeration, FakeTripModeration>();
        services.AddScoped<IStorageStatisticsSource, FakeStorageStatisticsSource>();
        services.AddAdministrationModule(EmptyConfiguration());

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IAdminService>());
    }
}
