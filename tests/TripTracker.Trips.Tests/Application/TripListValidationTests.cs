using CSharpFunctionalExtensions;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.SharedKernel.TripTracker.Trips;
using TripTracker.Trips.Tests.Fakes;

namespace TripTracker.Trips.Tests.Application;

/// <summary>Input the trip list refuses before it reaches the database.</summary>
public class TripListValidationTests
{
    private readonly TripsTestBed _bed = new();

    public TripListValidationTests()
    {
        _bed.User.SignInAs(TripsTestBed.Owner);
        _bed.SeedTrip(TripsTestBed.Owner, "Alps");
    }

    private Task<Result<PagedList<TripDto>, Error>> List(ListTripsQuery query) =>
        _bed.Service.ListAsync(query, CancellationToken.None);

    [Theory]
    [InlineData(ListTripsQuery.MaxPage + 1, 1)]
    [InlineData(ListTripsQuery.MaxPage + 1, ListTripsQuery.MaxPageSize)]
    [InlineData(int.MaxValue, 20)]
    [InlineData(int.MaxValue, ListTripsQuery.MaxPageSize)]
    public async Task List_WithAPageAboveTheLimit_IsAValidationError(int page, int pageSize)
    {
        var result = await List(new ListTripsQuery { Page = page, PageSize = pageSize });

        Assert.True(result.IsFailure);
        Assert.Equal(
            (ErrorType.VALIDATION, "value.too.large", "Page"),
            (result.Error.Type, result.Error.Code, result.Error.InvalidField));
    }

    [Fact]
    public async Task List_AtTheHighestPage_WithTheLargestSize_IsAnEmptyPage()
    {
        var result = await List(new ListTripsQuery
        {
            Page = ListTripsQuery.MaxPage,
            PageSize = ListTripsQuery.MaxPageSize,
        });

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.False(result.Value.HasNextPage);
    }

    [Fact]
    public void MaxPage_KeepsThePageArithmeticWithinAnInt()
    {
        checked
        {
            Assert.True((ListTripsQuery.MaxPage - 1) * ListTripsQuery.MaxPageSize > 0);

            // PagedList multiplies the page by its size to tell whether another page follows.
            Assert.True(ListTripsQuery.MaxPage * ListTripsQuery.MaxPageSize > 0);
        }
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("a\0b")]
    [InlineData("  Alps\0")]
    public async Task List_WithNulInTheSearch_IsAValidationError(string search)
    {
        var result = await List(new ListTripsQuery { Search = search });

        Assert.True(result.IsFailure);
        Assert.Equal(
            (ErrorType.VALIDATION, "value.is.invalid", "Search"),
            (result.Error.Type, result.Error.Code, result.Error.InvalidField));
    }

    // Only NUL is refused: the database accepts every other character, so those searches keep working.
    [Theory]
    [InlineData("a\tb")]
    [InlineData("a\nb")]
    [InlineData("100% _ \\ '")]
    [InlineData("Карпати 🏔")]
    public async Task List_WithOtherUnusualSearchText_IsAccepted(string search)
    {
        var result = await List(new ListTripsQuery { Search = search });

        Assert.True(result.IsSuccess);
    }
}
