using FluentValidation;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Application;

internal static class NulValidation
{
    /// <summary>
    /// Rejects the NUL character. PostgreSQL cannot receive it, so without this rule the request would fail in the
    /// database with a 500 instead of a 400.
    /// </summary>
    public static IRuleBuilderOptions<T, string> WithoutNul<T>(this IRuleBuilder<T, string> rule, string name) =>
        rule
            .Must(value => value is null || !value.Contains('\0'))
            .WithError(Errors.Validation.ValueIsInvalid(name, "must not contain the NUL character"));
}
