using FluentValidation;
using TripTracker.Profile.Domain;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Application;

/// <summary>
/// Checks everything about an update that must hold before anything is saved. Which names are otherwise valid is
/// decided by the module that owns the account.
/// </summary>
internal sealed class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequest>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(r => r.DisplayName)
            .Must(ProfileText.IsAllowedInName)
            .WithError(ProfileErrors.InvalidCharacters("DisplayName"));

        // The bio is checked in the form in which it will be saved.
        RuleFor(r => r.Bio)
            .Must(bio => (UserProfile.NormalizeBio(bio)?.Length ?? 0) <= UserProfile.BioMaxLength)
            .WithError(Errors.Validation.ValueTooLong("Bio", UserProfile.BioMaxLength))
            .Must(bio => ProfileText.IsAllowedInBio(UserProfile.NormalizeBio(bio)))
            .WithError(ProfileErrors.InvalidCharacters("Bio"));
    }
}
