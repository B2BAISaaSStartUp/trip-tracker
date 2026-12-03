using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using TripTracker.Api.Health;

namespace TripTracker.Api.Tests.Health;

public class DatabaseHealthCheckTests
{
    private static Task<HealthCheckResult> Check(DatabaseHealthCheck check) =>
        check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

    [Fact]
    public async Task Check_WhenEveryDatabaseAnswers_IsHealthy()
    {
        var check = new DatabaseHealthCheck(["a", "b"], NullLogger.Instance, (_, _) => Task.CompletedTask);

        Assert.Equal(HealthStatus.Healthy, (await Check(check)).Status);
    }

    [Fact]
    public async Task Check_WhenAConnectionFails_IsUnhealthy_WithoutTheExceptionText()
    {
        var check = new DatabaseHealthCheck(
            ["Host=secret-host"],
            NullLogger.Instance,
            (_, _) => throw new InvalidOperationException("password authentication failed for secret-host"));

        var result = await Check(check);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Null(result.Exception);
        Assert.DoesNotContain("secret-host", result.Description);
    }

    [Fact]
    public async Task Check_ProbesEachDistinctConnectionStringOnce()
    {
        var probed = new List<string>();
        var check = new DatabaseHealthCheck(
            ["same", "other", "same"],
            NullLogger.Instance,
            (connectionString, _) =>
            {
                probed.Add(connectionString);
                return Task.CompletedTask;
            });

        await Check(check);

        Assert.Equal(["same", "other"], probed);
    }

    [Fact]
    public async Task Check_WithoutConnectionStrings_IsUnhealthy()
    {
        var check = new DatabaseHealthCheck([], NullLogger.Instance, (_, _) => Task.CompletedTask);

        Assert.Equal(HealthStatus.Unhealthy, (await Check(check)).Status);
    }

    [Fact]
    public async Task Check_WhenTheRequestIsCancelled_Propagates()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var check = new DatabaseHealthCheck(
            ["a"],
            NullLogger.Instance,
            (_, token) => Task.FromCanceled(token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => check.CheckHealthAsync(new HealthCheckContext(), cancelled.Token));
    }
}
