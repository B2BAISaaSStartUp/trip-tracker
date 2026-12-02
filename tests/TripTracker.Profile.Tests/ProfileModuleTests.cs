using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Profile.Application;
using TripTracker.Profile.Contracts;
using TripTracker.Profile.Persistence;
using TripTracker.Profile.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Profile;

namespace TripTracker.Profile.Tests;

public class ProfileModuleTests
{
    private static IConfiguration Config(string? connectionString) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(connectionString is null
                ? []
                : new Dictionary<string, string?> { [$"ConnectionStrings:{ProfileModule.ConnectionStringName}"] = connectionString })
            .Build();

    /// <summary>The registrations the host owes the module.</summary>
    private static ServiceCollection HostServices(FakeCurrentUser user)
    {
        var account = new FakeProfileAccount(user);
        account.Names[user.UserId] = "Ann";

        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(user);
        services.AddSingleton<IProfileAccount>(account);
        services.AddSingleton<ITripCountSource>(new FakeTripCountSource(user));
        return services;
    }

    private static FakeCurrentUser SignedIn()
    {
        var user = new FakeCurrentUser();
        user.SignInAs(Guid.NewGuid());
        return user;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void AddProfileModule_WithoutConnectionString_Throws(string? connectionString)
    {
        var services = new ServiceCollection();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddProfileModule(Config(connectionString)));

        Assert.Contains("ConnectionStrings:Profile", error.Message);
    }

    [Fact]
    public void AddProfileModule_RegistersTheService_WithUnknownTravelStatisticsByDefault()
    {
        var services = HostServices(SignedIn());
        services.AddProfileModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IProfileService>());
        Assert.IsType<NoTravelStatistics>(scope.ServiceProvider.GetRequiredService<ITravelStatisticsSource>());
    }

    [Fact]
    public void AddProfileModule_RegistersADatabaseMigrator()
    {
        var services = HostServices(SignedIn());
        services.AddProfileModule(Config("Host=localhost;Database=offline"));

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.Contains(
            scope.ServiceProvider.GetServices<IDatabaseMigrator>(),
            migrator => migrator is ProfileDatabaseMigrator);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddProfileModule_LetsTheHostsTravelSourceWin_WheneverItIsRegistered(bool beforeTheModule)
    {
        var services = HostServices(SignedIn());
        if (beforeTheModule)
        {
            services.AddScoped<ITravelStatisticsSource, FakeTravelStatisticsSource>();
        }

        services.AddProfileModule(Config("Host=localhost;Database=offline"));
        if (!beforeTheModule)
        {
            services.AddScoped<ITravelStatisticsSource, FakeTravelStatisticsSource>();
        }

        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.IsType<FakeTravelStatisticsSource>(scope.ServiceProvider.GetRequiredService<ITravelStatisticsSource>());
    }

    [Fact]
    public async Task RegisteredServices_KeepDataBetweenRequests()
    {
        var services = HostServices(SignedIn());
        var database = Guid.NewGuid().ToString();
        ProfileModule.Register(services, db => db.UseInMemoryDatabase(database));
        using var provider = services.BuildServiceProvider(validateScopes: true);

        using (var scope = provider.CreateScope())
        {
            var profiles = scope.ServiceProvider.GetRequiredService<IProfileService>();
            await profiles.UpdateAsync(new UpdateProfileRequest("Ann", "Bio"), CancellationToken.None);
            using var file = new MemoryStream(TestImages.Png());
            await profiles.SetAvatarAsync(new AvatarUploadRequest(file, file.Length), CancellationToken.None);
        }

        using (var scope = provider.CreateScope())
        {
            var profiles = scope.ServiceProvider.GetRequiredService<IProfileService>();

            var profile = await profiles.GetAsync(CancellationToken.None);
            var avatar = await profiles.GetAvatarAsync(CancellationToken.None);

            Assert.Equal("Bio", profile.Value.Bio);
            Assert.True(profile.Value.HasAvatar);
            Assert.Equal(TestImages.Png(), avatar.Value.Content);
        }
    }
}
