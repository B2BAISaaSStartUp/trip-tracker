using System.Net;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using TripTracker.Api.Health;

namespace TripTracker.Api.Tests.Health;

public class ObjectStorageHealthCheckTests
{
    private static async Task<(HealthCheckResult Result, List<Uri> Requests)> Run(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var requests = new List<Uri>();
        using var client = new HttpClient(new StubHandler(request =>
        {
            requests.Add(request.RequestUri!);
            return respond(request);
        }))
        {
            BaseAddress = new Uri("http://minio:9000/"),
        };

        var result = await new ObjectStorageHealthCheck(client, NullLogger.Instance)
            .CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        return (result, requests);
    }

    [Fact]
    public async Task Check_WhenMinioIsLive_IsHealthy_AndAsksTheLivenessEndpoint()
    {
        var (result, requests) = await Run(_ => new HttpResponseMessage(HttpStatusCode.OK));

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(new Uri("http://minio:9000/minio/health/live"), Assert.Single(requests));
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task Check_WhenMinioAnswersWithAnError_IsUnhealthy(HttpStatusCode status)
    {
        var (result, _) = await Run(_ => new HttpResponseMessage(status));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task Check_WhenMinioIsNotReachable_IsUnhealthy_WithoutTheExceptionText()
    {
        var (result, _) = await Run(_ => throw new HttpRequestException("connection refused: minio:9000"));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Null(result.Exception);
        Assert.DoesNotContain("minio:9000", result.Description);
    }

    [Fact]
    public async Task Check_WhenTheClientTimesOut_IsUnhealthy()
    {
        var (result, _) = await Run(_ => throw new TaskCanceledException("The request timed out."));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
        {
            _respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(_respond(request));
    }
}
