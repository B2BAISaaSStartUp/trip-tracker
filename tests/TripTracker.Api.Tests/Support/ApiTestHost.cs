using System.Security.Claims;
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
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Framework;

namespace TripTracker.Api.Tests.Support;

/// <summary>
/// The real controllers, their routes, authorization attributes and the real current user on a test server. A request
/// is a guest's unless it names a user in <see cref="UserHeader"/>.
/// </summary>
internal static class ApiTestHost
{
    public const string UserHeader = "X-Test-User";

    public static async Task<IHost> StartAsync(Action<IServiceCollection> register)
    {
        var host = new HostBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddControllers().AddApplicationPart(typeof(TripsController).Assembly);
                    services.AddAuthentication(HeaderHandler.Scheme)
                        .AddScheme<AuthenticationSchemeOptions, HeaderHandler>(HeaderHandler.Scheme, null);
                    services.AddAuthorization();
                    services.AddHttpContextAccessor();
                    services.AddScoped<ICurrentUser, CurrentUser>();
                    register(services);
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

    /// <summary>A GET request, as a guest when <paramref name="userId"/> is <c>null</c>.</summary>
    public static HttpRequestMessage Get(string path, Guid? userId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (userId is { } id)
        {
            request.Headers.Add(UserHeader, id.ToString());
        }

        return request;
    }

    private sealed class HeaderHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public new const string Scheme = "header";

        public HeaderHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(UserHeader, out var userId))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var principal = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())], Scheme));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
        }
    }
}
