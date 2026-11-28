using TripTracker.Administration.Application;

namespace TripTracker.Administration.Tests.Fakes;

/// <summary>The real service over fakes of everything it depends on.</summary>
internal sealed class AdminTestBed
{
    public AdminTestBed()
    {
        Service = new AdminService(Users, Accounts, Trips, Moderation, Storage);
    }

    public FakeUserDirectory Users { get; } = new();

    public FakeUserManagement Accounts { get; } = new();

    public FakeTripModerationQuery Trips { get; } = new();

    public FakeTripModeration Moderation { get; } = new();

    public FakeStorageStatisticsSource Storage { get; } = new();

    public AdminService Service { get; }
}
