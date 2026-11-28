using FluentValidation;
using TripTracker.Identity.Domain;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Application;

/// <summary>The rules for a display name, shared by registration and renaming.</summary>
internal static class DisplayNameValidation
{
    public static IRuleBuilderOptions<T, string> ValidDisplayName<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithError(Errors.Validation.ValueIsRequired("DisplayName"))
            .MaximumLength(AppUser.DisplayNameMaxLength)
            .WithError(Errors.Validation.ValueTooLong("DisplayName", AppUser.DisplayNameMaxLength));
}

/// <summary>A requested new display name.</summary>
internal sealed record DisplayNameChange(string DisplayName);

internal sealed class DisplayNameChangeValidator : AbstractValidator<DisplayNameChange>
{
    public DisplayNameChangeValidator()
    {
        // Only renaming checks this. The database cannot store NUL, and no control character belongs in a name.
        RuleFor(c => c.DisplayName)
            .ValidDisplayName()
            .Must(name => name is null || !name.Any(char.IsControl))
            .WithError(Errors.Validation.ValueIsInvalid("DisplayName", "must not contain control characters"));
    }
}
