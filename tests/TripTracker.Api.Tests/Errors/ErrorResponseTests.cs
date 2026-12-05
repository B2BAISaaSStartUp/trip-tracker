using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TripTracker.Api.Controllers;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;
using TripTracker.SharedKernel.TripTracker.Framework.Middlewares;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Contracts;

namespace TripTracker.Api.Tests.Errors;

/// <summary>
/// What a client sees when a request cannot be read or the server fails: a code and a general message, never the
/// text of an exception. Runs the real controllers and the real MVC pipeline on a test server.
/// </summary>
public class ErrorResponseTests
{
    private const string Secret = "Host=db.internal;Password=hunter2";

    private readonly RecordingLoggerProvider _log = new();

    private async Task<IHost> StartAsync()
    {
        var host = new HostBuilder()
            .ConfigureLogging(logging => logging.ClearProviders().AddProvider(_log))
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddControllers()
                        .AddApplicationPart(typeof(TripsController).Assembly)
                        .ConfigureApiBehaviorOptions(options =>
                            options.InvalidModelStateResponseFactory = ModelStateToEnvelopeMapper.ToBadRequest);
                    services.AddAuthentication(SignedInHandler.Scheme)
                        .AddScheme<AuthenticationSchemeOptions, SignedInHandler>(SignedInHandler.Scheme, null);
                    services.AddAuthorization();
                    services.AddSingleton<ITripService>(new ThrowingTrips(Secret));
                    services.AddSingleton<IProfileService, UnusedProfiles>();
                })
                .Configure(app =>
                {
                    app.UseExceptionMiddleware();
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
                }))
            .Build();

        await host.StartAsync();
        return host;
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<(string Text, List<(string Code, string Message, string? Field)> Errors)> Read(
        HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(text);
        var errors = body.RootElement.GetProperty("errors").EnumerateArray()
            .Select(error => (
                error.GetProperty("code").GetString()!,
                error.GetProperty("message").GetString()!,
                error.GetProperty("invalidField").GetString()))
            .ToList();
        Assert.True(body.RootElement.GetProperty("isError").GetBoolean());

        return (text, errors);
    }

    private static void AssertOnlyTheGeneralMessage(List<(string Code, string Message, string? Field)> errors)
    {
        Assert.NotEmpty(errors);
        Assert.All(errors, error =>
        {
            Assert.Equal("common.validation.invalid_input", error.Code);
            Assert.Equal("The request is invalid.", error.Message);
        });
    }

    [Fact]
    public async Task UnhandledException_FromAService_ReturnsAGeneralErrorAndLogsTheException()
    {
        using var host = await StartAsync();

        var response = await host.GetTestClient().GetAsync($"/api/trips/{Guid.NewGuid()}");
        var (text, errors) = await Read(response);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(("server.internal", "An unexpected error occurred.", null), Assert.Single(errors));
        Assert.DoesNotContain("hunter2", text);
        Assert.DoesNotContain(nameof(InvalidOperationException), text);
        var logged = Assert.Single(_log.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal(Secret, Assert.IsType<InvalidOperationException>(logged.Exception).Message);
    }

    [Theory]
    [InlineData("{ \"title\": ")]
    [InlineData("not json at all")]
    [InlineData("{ \"title\": \"Alps\", \"startDate\": \"soon\", \"endDate\": \"2026-07-02\" }")]
    [InlineData("{ \"title\": 5, \"startDate\": \"2026-07-01\", \"endDate\": \"2026-07-02\" }")]
    public async Task RequestBody_ThatCannotBeRead_Returns400WithoutSerializerDetails(string body)
    {
        using var host = await StartAsync();

        var response = await host.GetTestClient().PostAsync("/api/trips", Json(body));
        var (text, errors) = await Read(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertOnlyTheGeneralMessage(errors);
        Assert.DoesNotContain("LineNumber", text);
        Assert.DoesNotContain("BytePosition", text);
        Assert.DoesNotContain("System.", text);

        // The serializer's own text is kept for whoever reads the log.
        Assert.Contains(_log.Entries, entry => entry.Message.Contains("LineNumber", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RequestBody_WithAWrongType_NamesTheField()
    {
        using var host = await StartAsync();

        var response = await host.GetTestClient().PostAsync(
            "/api/trips",
            Json("{ \"title\": \"Alps\", \"startDate\": \"soon\", \"endDate\": \"2026-07-02\" }"));
        var (_, errors) = await Read(response);

        Assert.Contains(errors, error => error.Field == "$.startDate");
    }

    [Fact]
    public async Task QueryValue_OfAWrongType_Returns400WithoutEchoingIt()
    {
        using var host = await StartAsync();

        var response = await host.GetTestClient().GetAsync("/api/trips?page=first-one");
        var (text, errors) = await Read(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertOnlyTheGeneralMessage(errors);
        Assert.DoesNotContain("first-one", text);
    }

    // An upload that breaks off, like one over the size limit, fails while the form is read.
    [Fact]
    public async Task UploadForm_ThatCannotBeRead_Returns400WithoutReaderDetails()
    {
        using var host = await StartAsync();
        var content = new ByteArrayContent(Encoding.ASCII.GetBytes(
            "--edge\r\nContent-Disposition: form-data; name=\"File\"; filename=\"a.png\"\r\n\r\npartial"));
        content.Headers.TryAddWithoutValidation("Content-Type", "multipart/form-data; boundary=edge");

        var response = await host.GetTestClient().PutAsync("/api/profile/avatar", content);
        var (text, errors) = await Read(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertOnlyTheGeneralMessage(errors);
        Assert.DoesNotContain("Stream", text);
        Assert.Contains(_log.Entries, entry => entry.Message.Contains("end of Stream", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Every request comes from the same signed-in user.</summary>
    private sealed class SignedInHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public new const string Scheme = "test";

        public SignedInHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(Scheme));
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme)));
        }
    }

    /// <summary>Reading a trip fails the way a broken database would.</summary>
    private sealed class ThrowingTrips : ITripService
    {
        private readonly string _message;

        public ThrowingTrips(string message)
        {
            _message = message;
        }

        public Task<Result<TripDto, Error>> GetAsync(Guid tripId, CancellationToken ct) =>
            throw new InvalidOperationException(_message);

        public Task<Result<TripDto, Error>> CreateAsync(CreateTripRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<PagedList<TripDto>, Error>> ListAsync(ListTripsQuery query, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<TripDto, Error>> UpdateAsync(Guid tripId, UpdateTripRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<UnitResult<Error>> DeleteAsync(Guid tripId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<TripDto, Error>> ChangeAccessLevelAsync(
            Guid tripId,
            TripAccessLevel level,
            CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<SharedTripDto, Error>> GetByShareTokenAsync(string shareToken, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    /// <summary>The avatar request never gets as far as the service.</summary>
    private sealed class UnusedProfiles : IProfileService
    {
        public Task<Result<ProfileDto, Error>> GetAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<Result<ProfileDto, Error>> UpdateAsync(UpdateProfileRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<ProfileDto, Error>> SetAvatarAsync(AvatarUploadRequest request, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Result<AvatarContent, Error>> GetAvatarAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<UnitResult<Error>> RemoveAvatarAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<Result<ProfileStatisticsDto, Error>> GetStatisticsAsync(CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<LogEntry> _entries = new();

        public IReadOnlyList<LogEntry> Entries => _entries.ToList();

        public ILogger CreateLogger(string categoryName) => new Recorder(_entries);

        public void Dispose()
        {
        }

        private sealed class Recorder : ILogger
        {
            private readonly System.Collections.Concurrent.ConcurrentQueue<LogEntry> _entries;

            public Recorder(System.Collections.Concurrent.ConcurrentQueue<LogEntry> entries)
            {
                _entries = entries;
            }

            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                _entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), exception));
        }
    }
}
