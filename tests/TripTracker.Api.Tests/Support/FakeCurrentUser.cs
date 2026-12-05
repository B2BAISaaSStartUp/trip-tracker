using TripTracker.SharedKernel.TripTracker.Core;

namespace TripTracker.Api.Tests.Support;

/// <summary>A guest while <see cref="Id"/> is <c>null</c>. Like the real one, a guest has no user id to read.</summary>
internal sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? Id { get; set; }

    public bool IsAuthenticated => Id is not null;

    public Guid UserId => Id ?? throw new InvalidOperationException("User is not authenticated");
}
