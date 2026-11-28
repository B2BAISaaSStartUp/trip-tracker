using CSharpFunctionalExtensions;
using TripTracker.Profile.Application;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.Profile;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Profile.Tests.Fakes;

/// <summary>The real profile service over fakes, with two accounts. Ann is signed in.</summary>
internal sealed class ProfileTestBed
{
    public ProfileTestBed(ITravelStatisticsSource? travel = null)
    {
        User = new FakeCurrentUser();
        Account = new FakeProfileAccount(User);
        Trips = new FakeTripCountSource(User);
        Account.Names[Ann] = "Ann";
        Account.Names[Bob] = "Bob";
        User.SignInAs(Ann);

        Service = new ProfileService(
            Repository,
            Account,
            Trips,
            travel ?? new NoTravelStatistics(),
            User,
            Clock);
    }

    public Guid Ann { get; } = Guid.NewGuid();

    public Guid Bob { get; } = Guid.NewGuid();

    public InMemoryProfileRepository Repository { get; } = new();

    public FakeClock Clock { get; } = new();

    public FakeCurrentUser User { get; }

    public FakeProfileAccount Account { get; }

    public FakeTripCountSource Trips { get; }

    public IProfileService Service { get; }

    public Task<Result<ProfileDto, Error>> GetAsync() => Service.GetAsync(CancellationToken.None);

    public Task<Result<ProfileDto, Error>> UpdateAsync(string? name, string? bio) =>
        Service.UpdateAsync(new UpdateProfileRequest(name!, bio), CancellationToken.None);

    public async Task<Result<ProfileDto, Error>> SetAvatarAsync(byte[] content, long? declaredLength = null)
    {
        using var stream = new MemoryStream(content);
        return await Service.SetAvatarAsync(
            new AvatarUploadRequest(stream, declaredLength ?? content.Length),
            CancellationToken.None);
    }

    public Task<Result<AvatarContent, Error>> GetAvatarAsync() => Service.GetAvatarAsync(CancellationToken.None);

    public Task<UnitResult<Error>> RemoveAvatarAsync() => Service.RemoveAvatarAsync(CancellationToken.None);

    public Task<Result<ProfileStatisticsDto, Error>> GetStatisticsAsync() =>
        Service.GetStatisticsAsync(CancellationToken.None);
}
