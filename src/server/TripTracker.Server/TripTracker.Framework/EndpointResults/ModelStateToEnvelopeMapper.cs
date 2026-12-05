using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;

public static class ModelStateToEnvelopeMapper
{
    private const string InvalidInputCode = "common.validation.invalid_input";
    private const string InvalidInputMessage = "The request is invalid.";

    /// <summary>
    /// Answers a request whose body, form or query could not be read. The framework's texts quote serializer and
    /// reader exceptions, so the client gets only the code, a fixed message and the field; the texts go to the log.
    /// </summary>
    public static IActionResult ToBadRequest(ActionContext context)
    {
        var logger = context.HttpContext.RequestServices
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger(typeof(ModelStateToEnvelopeMapper).FullName!);

        var errors = new List<Error>();
        foreach (var (field, entry) in context.ModelState)
        {
            foreach (var error in entry!.Errors)
            {
                logger.LogInformation(
                    error.Exception,
                    "Invalid request input in '{Field}': {Detail}",
                    field,
                    error.ErrorMessage);
                errors.Add(Error.Validation(InvalidInputCode, InvalidInputMessage, field));
            }
        }

        return new BadRequestObjectResult(
            Envelope.Error(new ErrorList(errors)));
    }
}
