using FluentValidation;
using TripTracker.SharedKernel.TripTracker.Core.Validation;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Application;

internal sealed class ListUsersQueryValidator : AbstractValidator<ListUsersQuery>
{
    public ListUsersQueryValidator()
    {
        RuleFor(q => q.Page)
            .GreaterThanOrEqualTo(1)
            .WithError(Errors.Validation.ValueTooSmall("Page", 1))
            .LessThanOrEqualTo(ListUsersQuery.MaxPage)
            .WithError(Errors.Validation.ValueTooLarge("Page", ListUsersQuery.MaxPage));

        RuleFor(q => q.PageSize)
            .InclusiveBetween(1, ListUsersQuery.MaxPageSize)
            .WithError(Errors.Validation.ValueIsInvalid("PageSize", $"must be between 1 and {ListUsersQuery.MaxPageSize}"));

        // PostgreSQL cannot even receive the NUL character, so such a search would fail in the database.
        RuleFor(q => q.Search)
            .MaximumLength(ListUsersQuery.SearchMaxLength)
            .WithError(Errors.Validation.ValueTooLong("Search", ListUsersQuery.SearchMaxLength))
            .Must(search => search is null || !search.Any(char.IsControl))
            .WithError(Errors.Validation.ValueIsInvalid("Search", "must not contain control characters"));
    }
}
