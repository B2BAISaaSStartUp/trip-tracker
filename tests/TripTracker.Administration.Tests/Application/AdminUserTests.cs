using TripTracker.Administration.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Administration.Tests.Application;

public class AdminUserTests
{
    private readonly AdminTestBed _bed = new();

    public static TheoryData<Error> BlockErrors() => new()
    {
        Error.NotFound("auth.user.not.found", "User was not found"),
        Error.Conflict("auth.admin.cannot.be.blocked", "An administrator account cannot be blocked"),
        Error.Conflict("auth.user.changed.concurrently", "The account was changed at the same time; try again"),
    };

    public static TheoryData<Error> UnblockErrors() => new()
    {
        Error.NotFound("auth.user.not.found", "User was not found"),
        Error.Conflict("auth.user.changed.concurrently", "The account was changed at the same time; try again"),
    };

    [Fact]
    public async Task ListUsers_PassesTheQueryOn_AndReturnsThePage()
    {
        var user = new UserDto(Guid.NewGuid(), "ann@example.test", "Ann", "User", false, DateTimeOffset.UnixEpoch);
        var page = new PagedList<UserDto> { Items = [user], TotalCount = 41, Page = 3, PageSize = 20 };
        _bed.Users.Page = page;
        var query = new ListUsersQuery { Search = "ann", Page = 3, PageSize = 20 };

        var result = await _bed.Service.ListUsersAsync(query, CancellationToken.None);

        Assert.Same(page, result.Value);
        Assert.Same(query, Assert.Single(_bed.Users.Queries));
    }

    [Fact]
    public async Task ListUsers_WithAnInvalidQuery_ReturnsTheDirectorysError()
    {
        var error = Error.Validation("value.is.invalid", "PageSize is invalid", "PageSize");
        _bed.Users.Page = error;

        var result = await _bed.Service.ListUsersAsync(new ListUsersQuery { PageSize = 0 }, CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task BlockUser_BlocksThatAccount_AndLeavesTripsAlone()
    {
        var userId = Guid.NewGuid();

        var result = await _bed.Service.BlockUserAsync(userId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(userId, Assert.Single(_bed.Accounts.Blocked));
        Assert.Empty(_bed.Accounts.Unblocked);
        Assert.Empty(_bed.Moderation.Hidden);
    }

    [Theory]
    [MemberData(nameof(BlockErrors))]
    public async Task BlockUser_WhenItFails_ReturnsTheSameError(Error error)
    {
        _bed.Accounts.Answer = error;

        var result = await _bed.Service.BlockUserAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task UnblockUser_UnblocksThatAccountOnly()
    {
        var userId = Guid.NewGuid();

        var result = await _bed.Service.UnblockUserAsync(userId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(userId, Assert.Single(_bed.Accounts.Unblocked));
        Assert.Empty(_bed.Accounts.Blocked);
    }

    [Theory]
    [MemberData(nameof(UnblockErrors))]
    public async Task UnblockUser_WhenItFails_ReturnsTheSameError(Error error)
    {
        _bed.Accounts.Answer = error;

        var result = await _bed.Service.UnblockUserAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(error, result.Error);
    }
}
