using FluentValidation;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;

namespace TripTracker.Trips.Application;

internal sealed class ListModerationTripsQueryValidator : AbstractValidator<ListModerationTripsQuery>
{
    public ListModerationTripsQueryValidator()
    {
        RuleFor(q => q.Page)
            .GreaterThanOrEqualTo(1)
            .WithError(Errors.Validation.ValueTooSmall("Page", 1))
            .LessThanOrEqualTo(ListModerationTripsQuery.MaxPage)
            .WithError(Errors.Validation.ValueTooLarge("Page", ListModerationTripsQuery.MaxPage));

        RuleFor(q => q.PageSize)
            .InclusiveBetween(1, ListModerationTripsQuery.MaxPageSize)
            .WithError(Errors.Validation.ValueIsInvalid(
                "PageSize",
                $"must be between 1 and {ListModerationTripsQuery.MaxPageSize}"));
    }
}
