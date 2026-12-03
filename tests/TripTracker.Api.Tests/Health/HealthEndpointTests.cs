using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using TripTracker.Api.Health;

namespace TripTracker.Api.Tests.Health;

public class HealthEndpointTests
{
    private static async Task<IHost> StartAsync(Action<IHealthChecksBuilder> addChecks)
    {
        var host = new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddRouting();
                    addChecks(services.AddHealthChecks());
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseEndpoints(endpoints => endpoints.MapHealthEndpoint());
                }))
            .Build();

        await host.StartAsync();
        return host;
    }

    [Fact]
    public async Task Health_WhenDependenciesAreAvailable_Returns200_WithoutSignIn()
    {
        using var host = await StartAsync(checks => checks
            .AddCheck("database", () => HealthCheckResult.Healthy())
            .AddCheck("storage", () => HealthCheckResult.Healthy()));

        var response = await host.GetTestClient().GetAsync("/health");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Healthy", body.RootElement.GetProperty("checks").GetProperty("database").GetString());
        Assert.Equal("Healthy", body.RootElement.GetProperty("checks").GetProperty("storage").GetString());
    }

    [Fact]
    public async Task Health_WhenADependencyIsUnavailable_Returns503_NamingTheFailedCheck()
    {
        using var host = await StartAsync(checks => checks
            .AddCheck("database", () => HealthCheckResult.Unhealthy("The database is not reachable."))
            .AddCheck("storage", () => HealthCheckResult.Healthy()));

        var response = await host.GetTestClient().GetAsync("/health");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", body.RootElement.GetProperty("status").GetString());
        Assert.Equal("Unhealthy", body.RootElement.GetProperty("checks").GetProperty("database").GetString());
        Assert.Equal("Healthy", body.RootElement.GetProperty("checks").GetProperty("storage").GetString());
    }

    [Fact]
    public async Task Health_WhenACheckThrows_Returns503_WithoutTheExceptionText()
    {
        using var host = await StartAsync(checks => checks
            .AddCheck("database", () => throw new InvalidOperationException("Password=hunter2")));

        var response = await host.GetTestClient().GetAsync("/health");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("hunter2", text);
    }

    [Fact]
    public async Task Health_IsNotCached()
    {
        using var host = await StartAsync(checks => checks.AddCheck("database", () => HealthCheckResult.Healthy()));

        var response = await host.GetTestClient().GetAsync("/health");

        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public void AddHealthEndpoint_RegistersTheDatabaseAndStorageChecks()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Identity"] = "Host=localhost;Database=offline",
                ["Photos:Storage:Endpoint"] = "http://minio:9000",
            })
            .Build();
        var services = new ServiceCollection();

        services.AddHealthEndpoint(configuration);
        using var provider = services.BuildServiceProvider();

        var names = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<HealthCheckServiceOptions>>()
            .Value.Registrations.Select(registration => registration.Name);
        Assert.Equal([HealthEndpoint.DatabaseCheckName, HealthEndpoint.StorageCheckName], names);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("minio")]
    [InlineData("ftp://minio")]
    public void AddHealthEndpoint_WithAnInvalidStorageEndpoint_Throws(string? endpoint)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Photos:Storage:Endpoint"] = endpoint })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddHealthEndpoint(configuration));

        Assert.Contains("Photos:Storage:Endpoint", error.Message);
    }
}
