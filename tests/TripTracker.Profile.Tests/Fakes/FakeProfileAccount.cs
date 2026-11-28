using CSharpFunctionalExtensions;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Fakes;

/// <summary>The accounts of another module: the names by user id, read and changed for the signed-in user only.</summary>
internal sealed class FakeProfileAccount : IProfileAccount
{
    private readonly FakeCurrentUser _currentUser;

    public FakeProfileAccount(FakeCurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    public Dictionary<Guid, string> Names { get; } = [];

    /// <summary>When set, renaming fails with this error.</summary>
    public Error? RenameError { get; set; }

    public List<string> RenameCalls { get; } = [];

    public int ReadCalls { get; private set; }

    public static Error NotFound() => Error.NotFound("auth.user.not.found", "User was not found");

    public Task<Result<string, Error>> GetDisplayNameAsync(CancellationToken ct)
    {
        ReadCalls++;
        Result<string, Error> result = Names.TryGetValue(_currentUser.UserId, out var name) ? name : NotFound();
        return Task.FromResult(result);
    }

    public Task<Result<string, Error>> ChangeDisplayNameAsync(string displayName, CancellationToken ct)
    {
        RenameCalls.Add(displayName);

        if (RenameError is not null)
        {
            return Task.FromResult(Result.Failure<string, Error>(RenameError));
        }

        if (!Names.ContainsKey(_currentUser.UserId))
        {
            return Task.FromResult(Result.Failure<string, Error>(NotFound()));
        }

        // The real owner of accounts trims the name.
        Names[_currentUser.UserId] = displayName.Trim();
        return Task.FromResult(Result.Success<string, Error>(Names[_currentUser.UserId]));
    }
}
