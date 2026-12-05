using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.SharedKernel.TripTracker.Framework.Middlewares;

public class ExceptionMiddleware
{
    private const string InternalErrorCode = "server.internal";
    private const string InternalErrorMessage = "An unexpected error occurred.";

    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionMiddleware> _logger;

    public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        // The details go to the log only: an exception message can name hosts, tables, file paths or secrets.
        _logger.LogError(exception, "Unhandled exception while processing a {Method} request.", context.Request.Method);

        var envelope = Envelope.Error(Error.Failure(InternalErrorCode, InternalErrorMessage));
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;

        await context.Response.WriteAsJsonAsync(envelope);
    }
}

public static class ExceptionMiddlewareExtensions
{
    public static IApplicationBuilder UseExceptionMiddleware(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<ExceptionMiddleware>();
    }
}
