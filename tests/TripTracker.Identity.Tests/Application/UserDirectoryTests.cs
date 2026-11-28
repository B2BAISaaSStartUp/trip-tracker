using CSharpFunctionalExtensions;
using TripTracker.Identity.Domain;
using TripTracker.Identity.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Tests.Application;

public class UserDirectoryTests : IDisposable
{
    private readonly IdentityTestBed _bed = new();

    public void Dispose() => _bed.Dispose();

    private Task<Result<PagedList<UserDto>, Error>> List(ListUsersQuery? query = null) =>
        _bed.Directory.ListAsync(query ?? new ListUsersQuery(), CancellationToken.None);

    private async Task<IReadOnlyList<string>> Search(string? text) =>
        (await List(new ListUsersQuery { Search = text })).Value.Items.Select(u => u.Email).ToList();

    /// <summary>Registers an account a minute after the previous one, so the order of creation is known.</summary>
    private async Task<UserDto> Account(string email, string name = "Name")
    {
        _bed.Clock.Advance(TimeSpan.FromMinutes(1));
        return (await _bed.RegisterAsync(email, displayName: name)).Value.User;
    }

    [Fact]
    public async Task List_WithoutAccounts_IsAnEmptyPage()
    {
        var page = (await List()).Value;

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
        Assert.Equal((1, ListUsersQuery.DefaultPageSize), (page.Page, page.PageSize));
    }

    [Fact]
    public async Task List_ReturnsTheNewestAccountsFirst()
    {
        await Account("first@example.com");
        await Account("second@example.com");
        await Account("third@example.com");

        var emails = await Search(null);

        Assert.Equal(["third@example.com", "second@example.com", "first@example.com"], emails);
    }

    [Fact]
    public async Task List_ShowsRoleAndBlockedState()
    {
        var blocked = await Account("blocked@example.com", "Blocked One");
        await _bed.Users.BlockAsync(blocked.Id, CancellationToken.None);

        var item = Assert.Single((await List()).Value.Items);

        Assert.Equal(blocked with { IsBlocked = true }, item);
        Assert.Equal(RoleNames.USER, item.Role);
    }

    // Accounts created at the same moment must still have one order, or pages would repeat and skip accounts.
    [Fact]
    public async Task List_PagesThroughAccountsCreatedAtTheSameTime_WithoutRepeatingAny()
    {
        var created = new List<Guid>();
        for (var i = 0; i < 7; i++)
        {
            created.Add((await _bed.RegisterAsync($"same{i}@example.com")).Value.User.Id);
        }

        var seen = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            var result = (await List(new ListUsersQuery { Page = page, PageSize = 2 })).Value;
            Assert.Equal(7, result.TotalCount);
            Assert.Equal(page < 4, result.HasNextPage);
            seen.AddRange(result.Items.Select(u => u.Id));
        }

        Assert.Equal(created.Order(), seen);
    }

    [Fact]
    public async Task List_AfterTheLastPage_IsEmpty_ButKeepsTheTotal()
    {
        await Account("only@example.com");

        var page = (await List(new ListUsersQuery { Page = ListUsersQuery.MaxPage, PageSize = ListUsersQuery.MaxPageSize }))
            .Value;

        Assert.Empty(page.Items);
        Assert.Equal(1, page.TotalCount);
        Assert.False(page.HasNextPage);
    }

    [Theory]
    [InlineData("marta", "marta.k@example.com")]
    [InlineData("MARTA.K@", "marta.k@example.com")]
    [InlineData("  kowal  ", "marta.k@example.com")]
    [InlineData("KOWAL", "marta.k@example.com")]
    [InlineData("дмитро", "second@other.org")]
    [InlineData("ДИКИЙ", "second@other.org")]
    [InlineData("other.org", "second@other.org")]
    public async Task Search_MatchesPartOfTheEmailOrName_IgnoringCase(string text, string expected)
    {
        await Account("marta.k@example.com", "Marta Kowal");
        await Account("second@other.org", "Дмитро Дикий");

        var emails = await Search(text);

        Assert.Equal([expected], emails);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Search_WhenBlank_KeepsEveryAccount(string? text)
    {
        await Account("a@example.com");
        await Account("b@example.com");

        Assert.Equal(2, (await Search(text)).Count);
    }

    [Theory]
    [InlineData("%")]
    [InlineData("a%com")]
    [InlineData("nobody")]
    public async Task Search_TakesTheTextLiterally(string text)
    {
        await Account("a@example.com");

        Assert.Empty(await Search(text));
    }

    [Theory]
    [InlineData(0, 20, "value.too.small", "Page")]
    [InlineData(-1, 20, "value.too.small", "Page")]
    [InlineData(ListUsersQuery.MaxPage + 1, 20, "value.too.large", "Page")]
    [InlineData(int.MaxValue, 100, "value.too.large", "Page")]
    [InlineData(1, 0, "value.is.invalid", "PageSize")]
    [InlineData(1, ListUsersQuery.MaxPageSize + 1, "value.is.invalid", "PageSize")]
    public async Task List_WithAPageOutOfRange_IsAValidationError(int page, int pageSize, string code, string field)
    {
        var result = await List(new ListUsersQuery { Page = page, PageSize = pageSize });

        ErrorAssert.Fails(result, ErrorType.VALIDATION, code);
        Assert.Equal(field, result.Error.InvalidField);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("a\0b")]
    [InlineData("a\nb")]
    public async Task Search_WithAControlCharacter_IsAValidationError(string text)
    {
        var result = await List(new ListUsersQuery { Search = text });

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.invalid");
        Assert.Equal("Search", result.Error.InvalidField);
    }

    [Fact]
    public async Task Search_HasAMaximumLength()
    {
        var longest = new string('a', ListUsersQuery.SearchMaxLength);

        Assert.True((await List(new ListUsersQuery { Search = longest })).IsSuccess);
        ErrorAssert.Fails(
            await List(new ListUsersQuery { Search = longest + "a" }),
            ErrorType.VALIDATION,
            "value.too.long");
    }

    [Fact]
    public void MaxPage_KeepsThePageArithmeticWithinAnInt()
    {
        checked
        {
            Assert.True((ListUsersQuery.MaxPage - 1) * ListUsersQuery.MaxPageSize > 0);

            // PagedList multiplies the page by its size to tell whether another page follows.
            Assert.True(ListUsersQuery.MaxPage * ListUsersQuery.MaxPageSize > 0);
        }
    }

    [Fact]
    public async Task Count_IncludesAdministratorsAndBlockedAccounts()
    {
        var blocked = await Account("blocked@example.com");
        await _bed.Users.BlockAsync(blocked.Id, CancellationToken.None);
        await Account("active@example.com");
        var admin = AppUser.Create("admin@example.com", "Admin", RoleNames.ADMIN, _bed.Clock.GetUtcNow());
        Assert.True((await _bed.Manager.CreateAsync(admin, IdentityTestBed.Password)).Succeeded);

        var count = await _bed.Directory.CountAsync(CancellationToken.None);

        Assert.Equal(3, count);
    }
}
