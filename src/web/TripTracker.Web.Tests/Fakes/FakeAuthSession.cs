using TripTracker.Web.Services;

namespace TripTracker.Web.Tests.Fakes;

internal sealed class FakeAuthSession : IAuthSession
{
    public bool AcceptsTokens { get; set; } = true;

    public List<string> SignIns { get; } = [];

    public string? AccessToken { get; set; }

    public Task<string?> GetAccessTokenAsync() => Task.FromResult(AccessToken);

    public Task<bool> SignInAsync(string accessToken)
    {
        SignIns.Add(accessToken);
        return Task.FromResult(AcceptsTokens);
    }

    public int SignOuts { get; private set; }

    public Task SignOutAsync()
    {
        SignOuts++;
        return Task.CompletedTask;
    }
}
