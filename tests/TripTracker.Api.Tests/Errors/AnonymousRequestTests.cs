using System.Net;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripTracker.Api.Controllers;

namespace TripTracker.Api.Tests.Errors;

/// <summary>
/// Every request that needs a login is answered 401 to a guest, in all trip modules. Runs the real controllers and
/// their authorization attributes on a test server; no service is registered, because none may be reached.
/// </summary>
public class AnonymousRequestTests
{
    private const string Trip = "/api/trips/11111111-1111-1111-1111-111111111111";
    private const string Item = "22222222-2222-2222-2222-222222222222";

    private static async Task<IHost> StartAsync()
    {
        var host = new HostBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddControllers().AddApplicationPart(typeof(TripsController).Assembly);
                    services.AddAuthentication(GuestHandler.Scheme)
                        .AddScheme<AuthenticationSchemeOptions, GuestHandler>(GuestHandler.Scheme, null);
                    services.AddAuthorization();
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                }))
            .Build();

        await host.StartAsync();
        return host;
    }

    [Theory]
    [InlineData("GET", "/api/trips")]
    [InlineData("POST", "/api/trips")]
    [InlineData("GET", Trip)]
    [InlineData("PUT", Trip)]
    [InlineData("DELETE", Trip)]
    [InlineData("PUT", Trip + "/access-level")]
    [InlineData("POST", Trip + "/track/points")]
    [InlineData("POST", Trip + "/track/finish")]
    [InlineData("POST", Trip + "/markers")]
    [InlineData("PUT", Trip + "/markers/" + Item)]
    [InlineData("DELETE", Trip + "/markers/" + Item)]
    [InlineData("POST", Trip + "/photos")]
    [InlineData("PUT", Trip + "/photos/" + Item + "/marker")]
    [InlineData("DELETE", Trip + "/photos/" + Item)]
    public async Task Request_WithoutALogin_Returns401(string method, string path)
    {
        using var host = await StartAsync();

        var response = await host.GetTestClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>No request carries a login.</summary>
    private sealed class GuestHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public new const string Scheme = "guest";

        public GuestHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());
    }
}
