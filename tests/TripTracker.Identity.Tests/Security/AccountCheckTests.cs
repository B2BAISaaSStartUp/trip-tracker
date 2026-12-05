using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TripTracker.Identity.Domain;
using TripTracker.Identity.Persistence;
using TripTracker.Identity.Security;
using TripTracker.Identity.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.SharedKernel.TripTracker.Identity;

namespace TripTracker.Identity.Tests.Security;

/// <summary>Authenticates requests with the real JWT bearer handler, as the Api configures it.</summary>
public class AccountCheckTests : IDisposable
{
    private readonly IdentityTestBed _bed = new();

    public void Dispose() => _bed.Dispose();

    private async Task<T> InRequest<T>(string token, Func<HttpContext, Task<T>> run)
    {
        using var scope = _bed.Scopes.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer " + token;
        return await run(context);
    }

    private Task<AuthenticateResult> Authenticate(string token) =>
        InRequest(token, context => context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme));

    private async Task<AuthResponse> Account(string email = IdentityTestBed.Email) =>
        (await _bed.RegisterAsync(email)).Value;

    /// <summary>
    /// A correctly signed token that claims the role the test says. It carries the account's real security stamp,
    /// so that only the role can make it fail.
    /// </summary>
    private async Task<string> TokenClaiming(Guid userId, string role)
    {
        var claimed = AppUser.Create("claimed@example.com", "Claimed", role, _bed.Clock.GetUtcNow());
        claimed.Id = userId;
        claimed.SecurityStamp = (await _bed.Manager.FindByIdAsync(userId.ToString()))?.SecurityStamp;
        return _bed.Tokens.CreateAccessToken(claimed).Value;
    }

    private string SignedToken(params Claim[] claims) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _bed.Jwt.Issuer,
            Audience = _bed.Jwt.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_bed.Jwt.SigningKey)),
                SecurityAlgorithms.HmacSha256),
        });

    [Fact]
    public async Task Token_OfAnActiveAccount_IsAccepted()
    {
        var account = await Account();

        var result = await Authenticate(account.AccessToken);

        Assert.True(result.Succeeded);
        Assert.Equal(account.User.Id.ToString(), result.Principal!.FindFirst("sub")!.Value);
    }

    [Fact]
    public async Task Token_IssuedBeforeABlock_IsRejectedFromTheNextRequest()
    {
        var account = await Account();
        Assert.True((await Authenticate(account.AccessToken)).Succeeded);

        await _bed.Users.BlockAsync(account.User.Id, CancellationToken.None);

        Assert.False((await Authenticate(account.AccessToken)).Succeeded);
    }

    // The bug this guards against: the check saw only "is the account blocked now", so a token from before the
    // block worked again as soon as the administrator unblocked the account.
    [Fact]
    public async Task Token_IssuedBeforeABlock_StaysRejectedAfterTheUnblock()
    {
        var account = await Account();
        await _bed.Users.BlockAsync(account.User.Id, CancellationToken.None);
        Assert.True((await _bed.Users.UnblockAsync(account.User.Id, CancellationToken.None)).IsSuccess);

        Assert.False((await Authenticate(account.AccessToken)).Succeeded);
    }

    [Fact]
    public async Task Token_IssuedAfterTheUnblock_IsAccepted()
    {
        var account = await Account();
        await _bed.Users.BlockAsync(account.User.Id, CancellationToken.None);
        await _bed.Users.UnblockAsync(account.User.Id, CancellationToken.None);

        var again = await _bed.Auth.LoginAsync(
            new LoginRequest(IdentityTestBed.Email, IdentityTestBed.Password),
            CancellationToken.None);

        Assert.True((await Authenticate(again.Value.AccessToken)).Succeeded);
    }

    [Fact]
    public async Task Token_AfterARename_IsStillAccepted()
    {
        var account = await Account();
        _bed.User.SignInAs(account.User.Id);

        await _bed.DisplayNames.ChangeOwnAsync("New name", CancellationToken.None);

        Assert.True((await Authenticate(account.AccessToken)).Succeeded);
    }

    [Fact]
    public async Task Token_WithoutTheStampClaim_IsRejected()
    {
        var account = await Account();

        var result = await Authenticate(SignedToken(
            new Claim("sub", account.User.Id.ToString()),
            new Claim("role", RoleNames.USER)));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Token_WithAnotherStamp_IsRejected()
    {
        var account = await Account();

        var result = await Authenticate(SignedToken(
            new Claim("sub", account.User.Id.ToString()),
            new Claim("role", RoleNames.USER),
            new Claim(TokenClaims.SecurityStamp, "not-the-stored-stamp")));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Token_OfAnotherAccount_IsNotAffectedByABlock()
    {
        var blocked = await Account();
        var other = await Account("other@example.com");

        await _bed.Users.BlockAsync(blocked.User.Id, CancellationToken.None);

        Assert.True((await Authenticate(other.AccessToken)).Succeeded);
    }

    [Fact]
    public async Task Token_OfADeletedAccount_IsRejected()
    {
        var account = await Account();
        var user = await _bed.Manager.FindByIdAsync(account.User.Id.ToString());
        Assert.True((await _bed.Manager.DeleteAsync(user!)).Succeeded);

        Assert.False((await Authenticate(account.AccessToken)).Succeeded);
    }

    [Theory]
    [InlineData(RoleNames.ADMIN)]
    [InlineData("SomethingElse")]
    public async Task Token_ClaimingAnotherRoleThanTheStoredOne_IsRejected(string claimedRole)
    {
        var account = await Account();

        var result = await Authenticate(await TokenClaiming(account.User.Id, claimedRole));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Token_OfAUserWhoIsNowAnAdministrator_IsRejected_AndOneWithTheStoredRoleIsAccepted()
    {
        var admin = AppUser.Create("admin@example.com", "Admin", RoleNames.ADMIN, _bed.Clock.GetUtcNow());
        Assert.True((await _bed.Manager.CreateAsync(admin, IdentityTestBed.Password)).Succeeded);

        Assert.False((await Authenticate(await TokenClaiming(admin.Id, RoleNames.USER))).Succeeded);
        Assert.True((await Authenticate(await TokenClaiming(admin.Id, RoleNames.ADMIN))).Succeeded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public async Task Token_WithoutAUsableSubject_IsRejected(string? subject)
    {
        await Account();
        var claims = new List<Claim> { new("role", RoleNames.USER) };
        if (subject is not null)
        {
            claims.Add(new Claim("sub", subject));
        }

        Assert.False((await Authenticate(SignedToken([.. claims]))).Succeeded);
    }

    [Fact]
    public async Task Token_WithoutARole_IsRejected()
    {
        var account = await Account();

        var result = await Authenticate(SignedToken(new Claim("sub", account.User.Id.ToString())));

        Assert.False(result.Succeeded);
    }

    // The rest of the request must read the account itself, not get the copy the check looked at.
    [Fact]
    public async Task Check_LeavesNothingLoadedInTheRequest()
    {
        var account = await Account();

        var loaded = await InRequest(account.AccessToken, async context =>
        {
            Assert.True((await context.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme)).Succeeded);
            return context.RequestServices.GetRequiredService<IdentityStoreDbContext>().ChangeTracker.Entries().Count();
        });

        Assert.Equal(0, loaded);
    }

    private Task<(int Status, string Header)> Challenge(string token) =>
        InRequest(token, async context =>
        {
            await context.ChallengeAsync(JwtBearerDefaults.AuthenticationScheme);
            return (context.Response.StatusCode, context.Response.Headers.WWWAuthenticate.ToString());
        });

    [Fact]
    public async Task Challenge_AfterARejection_Answers401_WithoutSayingWhy()
    {
        var account = await Account();
        await _bed.Users.BlockAsync(account.User.Id, CancellationToken.None);

        var (status, header) = await Challenge(account.AccessToken);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.Equal("Bearer error=\"invalid_token\"", header);
    }

    // The handler's default is to describe the failure with text taken from the validation exception.
    [Theory]
    [InlineData("expired")]
    [InlineData("other key")]
    [InlineData("other issuer")]
    [InlineData("other audience")]
    [InlineData("not a token")]
    public async Task Challenge_ForAnUnusableToken_Answers401_WithoutSayingWhy(string flaw)
    {
        var (status, header) = await Challenge(UnusableToken(flaw));

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.Equal("Bearer error=\"invalid_token\"", header);
    }

    [Fact]
    public async Task Challenge_WithoutAToken_NamesOnlyTheScheme()
    {
        var (status, header) = await Challenge(string.Empty);

        Assert.Equal(StatusCodes.Status401Unauthorized, status);
        Assert.Equal("Bearer", header);
    }

    private string UnusableToken(string flaw)
    {
        if (flaw == "not a token")
        {
            return "not-a-token";
        }

        var now = DateTime.UtcNow;
        var expires = flaw == "expired" ? now.AddMinutes(-10) : now.AddMinutes(10);
        var key = flaw == "other key" ? new string('x', 48) : _bed.Jwt.SigningKey;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = flaw == "other issuer" ? "someone-else" : _bed.Jwt.Issuer,
            Audience = flaw == "other audience" ? "someone-else" : _bed.Jwt.Audience,
            IssuedAt = now.AddMinutes(-20),
            NotBefore = now.AddMinutes(-20),
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
                SecurityAlgorithms.HmacSha256),
        });
    }
}
