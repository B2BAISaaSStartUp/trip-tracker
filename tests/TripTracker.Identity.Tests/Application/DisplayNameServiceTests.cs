using System.IdentityModel.Tokens.Jwt;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Identity.Contracts;
using TripTracker.Identity.Domain;
using TripTracker.Identity.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Identity.Tests.Application;

public class DisplayNameServiceTests : IDisposable
{
    private readonly IdentityTestBed _bed = new();

    public void Dispose() => _bed.Dispose();

    private Task<Result<UserDto, Error>> Rename(string? name) =>
        _bed.DisplayNames.ChangeOwnAsync(name!, CancellationToken.None);

    private async Task<AuthResponse> SignedInAccount()
    {
        var registered = (await _bed.RegisterAsync()).Value;
        _bed.User.SignInAs(registered.User.Id);
        return registered;
    }

    private static string NameClaim(string accessToken) =>
        new JwtSecurityTokenHandler().ReadJwtToken(accessToken).Claims.Single(c => c.Type == "name").Value;

    [Fact]
    public async Task ChangeOwn_RenamesTheAccount_AndTrimsTheName()
    {
        await SignedInAccount();

        var result = await Rename("  New Name  ");

        Assert.True(result.IsSuccess);
        Assert.Equal("New Name", result.Value.DisplayName);
        var current = await _bed.Auth.GetCurrentUserAsync(CancellationToken.None);
        Assert.Equal("New Name", current.Value.DisplayName);
    }

    [Fact]
    public async Task ChangeOwn_ChangesNothingElse()
    {
        var before = (await SignedInAccount()).User;

        var after = (await Rename("New Name")).Value;

        Assert.Equal(before with { DisplayName = "New Name" }, after);
        var login = await _bed.Auth.LoginAsync(
            new LoginRequest(IdentityTestBed.Email, IdentityTestBed.Password),
            CancellationToken.None);
        Assert.True(login.IsSuccess);
    }

    [Fact]
    public async Task ChangeOwn_LeavesOtherAccountsAlone()
    {
        var other = (await _bed.RegisterAsync("other@example.com", displayName: "Other")).Value.User;
        await SignedInAccount();

        await Rename("New Name");

        var unchanged = await _bed.Users.GetByIdAsync(other.Id, CancellationToken.None);
        Assert.Equal("Other", unchanged.Value.DisplayName);
    }

    [Fact]
    public async Task ChangeOwn_IssuedTokenKeepsTheOldName_NewTokensCarryTheNewOne()
    {
        var before = await SignedInAccount();

        await Rename("New Name");

        Assert.Equal("Traveller", NameClaim(before.AccessToken));
        var refreshed = await _bed.Auth.RefreshAsync(new RefreshRequest(before.RefreshToken), CancellationToken.None);
        Assert.Equal("New Name", NameClaim(refreshed.Value.AccessToken));
        var login = await _bed.Auth.LoginAsync(
            new LoginRequest(IdentityTestBed.Email, IdentityTestBed.Password),
            CancellationToken.None);
        Assert.Equal("New Name", NameClaim(login.Value.AccessToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ChangeOwn_WithoutAName_IsAValidationError(string? name)
    {
        await SignedInAccount();

        var result = await Rename(name);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.required");
        Assert.Equal("DisplayName", result.Error.InvalidField);
    }

    [Fact]
    public async Task ChangeOwn_AcceptsTheLongestName()
    {
        await SignedInAccount();
        var longest = new string('n', AppUser.DisplayNameMaxLength);

        var result = await Rename(longest);

        Assert.Equal(longest, result.Value.DisplayName);
    }

    [Fact]
    public async Task ChangeOwn_WithATooLongName_IsAValidationError_AndKeepsTheOldName()
    {
        await SignedInAccount();

        var result = await Rename(new string('n', AppUser.DisplayNameMaxLength + 1));

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.too.long");
        Assert.Equal("DisplayName", result.Error.InvalidField);
        var current = await _bed.Auth.GetCurrentUserAsync(CancellationToken.None);
        Assert.Equal("Traveller", current.Value.DisplayName);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("New\0Name")]
    [InlineData("New\nName")]
    [InlineData("New\tName")]
    [InlineData("New\u0007Name")]
    [InlineData("New\u007FName")]
    [InlineData("New\u009FName")]
    [InlineData("New Name\r\n")]
    public async Task ChangeOwn_WithAControlCharacter_IsAValidationError_AndKeepsTheOldName(string name)
    {
        await SignedInAccount();

        var result = await Rename(name);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.invalid");
        Assert.Equal("DisplayName", result.Error.InvalidField);
        var current = await _bed.Auth.GetCurrentUserAsync(CancellationToken.None);
        Assert.Equal("Traveller", current.Value.DisplayName);
    }

    [Theory]
    [InlineData("Дмитро Дикий")]
    [InlineData("Zoë O'Brien-Núñez")]
    [InlineData("山田 太郎")]
    [InlineData("Ann \U0001F30D")]
    public async Task ChangeOwn_WithOtherUnicodeText_Succeeds(string name)
    {
        await SignedInAccount();

        var result = await Rename(name);

        Assert.Equal(name, result.Value.DisplayName);
    }

    /// <summary>Reads the account as a new request would, past anything this test's scope has cached.</summary>
    private async Task<AppUser?> Stored(Guid userId)
    {
        using var scope = _bed.Scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByIdAsync(userId.ToString());
    }

    /// <summary>
    /// Makes this scope read the account, then lets another request act. Whatever this scope writes next is based
    /// on what it read before, which is how two overlapping requests collide.
    /// </summary>
    private async Task ReadThenLetAnotherRequest(Guid userId, Func<IServiceProvider, Task> otherRequest)
    {
        Assert.NotNull(await _bed.Manager.FindByIdAsync(userId.ToString()));
        using var scope = _bed.Scopes.CreateScope();
        await otherRequest(scope.ServiceProvider);
    }

    private static async Task RenameIn(IServiceProvider request, string name)
    {
        var result = await request.GetRequiredService<IDisplayNameService>().ChangeOwnAsync(name, CancellationToken.None);
        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("Traveller")]
    [InlineData("  Traveller  ")]
    public async Task ChangeOwn_WithTheCurrentName_WritesNothing(string name)
    {
        var id = (await SignedInAccount()).User.Id;
        var before = (await Stored(id))!.ConcurrencyStamp;

        var result = await Rename(name);

        Assert.Equal("Traveller", result.Value.DisplayName);
        // Every write through ASP.NET Core Identity gives the account a new stamp.
        Assert.Equal(before, (await Stored(id))!.ConcurrencyStamp);
    }

    [Fact]
    public async Task ChangeOwn_OfOnlyTheLetterCase_IsSaved()
    {
        var id = (await SignedInAccount()).User.Id;

        await Rename("traveller");

        Assert.Equal("traveller", (await Stored(id))!.DisplayName);
    }

    [Fact]
    public async Task ChangeOwn_WithTheCurrentName_DoesNotCollideWithAnotherWrite()
    {
        var id = (await SignedInAccount()).User.Id;
        await ReadThenLetAnotherRequest(id, request =>
            request.GetRequiredService<IUserManagement>().BlockAsync(id, CancellationToken.None));

        var result = await Rename("Traveller");

        Assert.True(result.IsSuccess);
        Assert.True((await Stored(id))!.IsBlocked);
    }

    [Fact]
    public async Task ChangeOwn_WhenAnotherRequestStoredTheSameNameFirst_Succeeds_WithoutWritingAgain()
    {
        var id = (await SignedInAccount()).User.Id;
        await ReadThenLetAnotherRequest(id, request => RenameIn(request, "New Name"));
        var afterTheOther = (await Stored(id))!.ConcurrencyStamp;

        var result = await Rename("  New Name ");

        Assert.True(result.IsSuccess);
        Assert.Equal("New Name", result.Value.DisplayName);
        Assert.Equal(afterTheOther, (await Stored(id))!.ConcurrencyStamp);
    }

    [Fact]
    public async Task ChangeOwn_WhenAnotherRequestStoredADifferentNameFirst_IsAConflict_AndKeepsThatName()
    {
        var id = (await SignedInAccount()).User.Id;
        await ReadThenLetAnotherRequest(id, request => RenameIn(request, "Theirs"));

        var result = await Rename("Mine");

        ErrorAssert.Fails(result, ErrorType.CONFLICT, "auth.user.changed.concurrently");
        Assert.Equal("Theirs", (await Stored(id))!.DisplayName);
    }

    [Fact]
    public async Task ChangeOwn_WhenTheAccountWasWrittenForAnotherReason_IsAConflict()
    {
        var id = (await SignedInAccount()).User.Id;
        await ReadThenLetAnotherRequest(id, request =>
            request.GetRequiredService<IUserManagement>().BlockAsync(id, CancellationToken.None));

        var result = await Rename("New Name");

        ErrorAssert.Fails(result, ErrorType.CONFLICT, "auth.user.changed.concurrently");
        var stored = (await Stored(id))!;
        Assert.Equal("Traveller", stored.DisplayName);
        Assert.True(stored.IsBlocked);
    }

    [Fact]
    public async Task ChangeOwn_WhenTheAccountWasDeletedMeanwhile_IsNotFound()
    {
        var id = (await SignedInAccount()).User.Id;
        await ReadThenLetAnotherRequest(id, async request =>
        {
            var users = request.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.DeleteAsync((await users.FindByIdAsync(id.ToString()))!)).Succeeded);
        });

        var result = await Rename("New Name");

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND, "auth.user.not.found");
    }

    [Fact]
    public async Task ChangeOwn_WhenSignedOut_IsUnauthorized()
    {
        var result = await Rename("New Name");

        ErrorAssert.Fails(result, ErrorType.UNAUTHORIZED, "auth.user.not.authenticated");
    }

    [Fact]
    public async Task ChangeOwn_ForAMissingAccount_IsNotFound()
    {
        _bed.User.SignInAs(Guid.NewGuid());

        var result = await Rename("New Name");

        ErrorAssert.Fails(result, ErrorType.NOT_FOUND, "auth.user.not.found");
    }
}
