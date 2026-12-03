using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TripTracker.SharedKernel.TripTracker.Identity;
using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;
using TripTracker.Web.Pages;
using TripTracker.Web.Services;
using TripTracker.Web.Tests.Fakes;

namespace TripTracker.Web.Tests.Pages;

public sealed class RegisterPageTests : IAsyncLifetime
{
    private const string PasswordHint = "Use at least 8 characters, with a letter and a digit";

    private readonly BunitContext _context = new();
    private readonly FakeApiClient _api = new();
    private readonly FakeAuthSession _session = new();

    public RegisterPageTests()
    {
        _context.JSInterop.Mode = JSRuntimeMode.Loose;
        _context.Services.AddMudServices();
        _context.Services.AddSingleton<IApiClient>(_api);
        _context.Services.AddSingleton<IAuthSession>(_session);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    // MudBlazor registers services that can only be disposed asynchronously.
    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public void Register_ExplainsThePasswordRuleWithoutAskingForALowercaseLetter()
    {
        var page = _context.Render<Register>();

        Assert.Contains("At least 8 characters, with a letter and a digit", page.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("lowercase", page.Markup, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Register_EmptyForm_ShowsRequiredMessagesWithoutCallingTheApi()
    {
        var page = _context.Render<Register>();

        Submit(page);

        page.WaitForAssertion(() =>
        {
            Assert.Contains("Name is required", page.Markup, StringComparison.Ordinal);
            Assert.Contains("E-mail is required", page.Markup, StringComparison.Ordinal);
            Assert.Contains("Password is required", page.Markup, StringComparison.Ordinal);
        });
        Assert.Empty(_api.Registrations);
    }

    [Theory]
    [InlineData("short1")]
    [InlineData("nodigitshere")]
    [InlineData("PASSWORDONLY")]
    [InlineData("12345678")]
    public void Register_WeakPassword_ShowsTheRuleWithoutCallingTheApi(string password)
    {
        var page = _context.Render<Register>();
        Fill(page, "Ann", "ann@example.com", password);

        Submit(page);

        page.WaitForAssertion(() => Assert.Contains(PasswordHint, page.Markup, StringComparison.Ordinal));
        Assert.Empty(_api.Registrations);
    }

    // Uppercase letters count: the old rule demanded a lowercase one and rejected PASSWORD1.
    [Theory]
    [InlineData("PASSWORD1")]
    [InlineData("password1")]
    [InlineData("Passw0rd")]
    public void Register_PasswordWithALetterAndADigit_IsSentToTheApi(string password)
    {
        var page = _context.Render<Register>();
        Fill(page, "Ann", "ann@example.com", password);

        Submit(page);

        page.WaitForAssertion(() => Assert.Single(_api.Registrations));
        Assert.Equal(password, _api.Registrations[0].Password);
        Assert.DoesNotContain(PasswordHint, page.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public void Register_Success_SendsTrimmedValues_SignsInAndOpensTrips()
    {
        var page = _context.Render<Register>();
        Fill(page, "  Ann  ", "  ann@example.com  ", "PASSWORD1");

        Submit(page);

        var navigation = _context.Services.GetRequiredService<NavigationManager>();
        page.WaitForAssertion(() => Assert.EndsWith("/trips", navigation.Uri, StringComparison.Ordinal));
        Assert.Equal(new RegisterRequest("ann@example.com", "PASSWORD1", "Ann"), Assert.Single(_api.Registrations));
        Assert.Equal("access-token", Assert.Single(_session.SignIns));
    }

    [Fact]
    public void Register_ApiError_ShowsItsMessageAndDoesNotSignIn()
    {
        _api.AuthResult = ApiResult<AuthResponse>.Failure(
            [new ApiError("auth.email.taken", "An account with this e-mail already exists", ErrorType.ALREADY_EXISTS)]);
        var page = _context.Render<Register>();
        Fill(page, "Ann", "ann@example.com", "PASSWORD1");

        Submit(page);

        page.WaitForAssertion(() =>
            Assert.Contains("already exists", page.Find("[role=alert]").TextContent, StringComparison.Ordinal));
        Assert.Empty(_session.SignIns);
    }

    private static void Fill(IRenderedComponent<Register> page, string name, string email, string password)
    {
        page.Find("input[type=text]").Change(name);
        page.Find("input[type=email]").Change(email);
        page.Find("input[type=password]").Change(password);
    }

    private static void Submit(IRenderedComponent<Register> page) =>
        page.FindAll("button").Single(b => b.TextContent.Trim() == "Register").Click();
}
