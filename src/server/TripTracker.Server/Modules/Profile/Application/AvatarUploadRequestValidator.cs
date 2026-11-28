using FluentValidation;
using TripTracker.Profile.Contracts;
using TripTracker.Profile.Domain;
using TripTracker.SharedKernel.TripTracker.Core.Validation;

namespace TripTracker.Profile.Application;

/// <summary>Checks the declared size, so an obviously wrong file is rejected before it is read.</summary>
internal sealed class AvatarUploadRequestValidator : AbstractValidator<AvatarUploadRequest>
{
    public AvatarUploadRequestValidator()
    {
        RuleFor(r => r.Length)
            .GreaterThan(0).WithError(ProfileErrors.AvatarRequired())
            .LessThanOrEqualTo(AvatarLimits.MaxFileSizeBytes).WithError(ProfileErrors.AvatarTooLarge())
            .OverridePropertyName("File");
    }
}
