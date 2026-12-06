using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;

namespace TripTracker.Web.Tests.Models;

public class AdminMessagesTests
{
    [Theory]
    [InlineData("auth.admin.cannot.be.blocked", ErrorType.CONFLICT, "Administrator accounts cannot be blocked.")]
    [InlineData("trip.moderation.not.public", ErrorType.CONFLICT, "Only public trips can be hidden. The owner may have changed this trip.")]
    [InlineData("auth.user.not.found", ErrorType.NOT_FOUND, "This item no longer exists. Refresh the list.")]
    [InlineData("trip.not.found", ErrorType.NOT_FOUND, "This item no longer exists. Refresh the list.")]
    [InlineData("auth.user.changed.concurrently", ErrorType.CONFLICT, "The account was changed at the same time. Try again.")]
    [InlineData("client.access.forbidden", ErrorType.FORBIDDEN, "You are not allowed to do this.")]
    [InlineData("client.auth.required", ErrorType.UNAUTHORIZED, "You are not allowed to do this.")]
    [InlineData("client.network.unreachable", ErrorType.FAILURE, "Could not reach the server. Check your connection and try again.")]
    [InlineData("client.network.timeout", ErrorType.FAILURE, "Could not reach the server. Check your connection and try again.")]
    [InlineData("server.internal", ErrorType.INTERNAL, "The action failed. Try again later.")]
    [InlineData("something.new", ErrorType.VALIDATION, "The action failed. Try again later.")]
    public void Action_ByCodeOrKind_IsAFixedMessageNeverTheServerText(string code, ErrorType type, string expected)
    {
        var message = AdminMessages.Action([new ApiError(code, "SERVER TEXT with details", type)]);

        Assert.Equal(expected, message);
    }

    [Theory]
    [InlineData("client.access.forbidden", ErrorType.FORBIDDEN, "You are not allowed to see this.")]
    [InlineData("client.auth.required", ErrorType.UNAUTHORIZED, "You are not allowed to see this.")]
    [InlineData("client.network.unreachable", ErrorType.FAILURE, "Could not reach the server. Check your connection and try again.")]
    [InlineData("server.internal", ErrorType.INTERNAL, "This could not be loaded. Try again later.")]
    [InlineData("client.request.invalid", ErrorType.VALIDATION, "This could not be loaded. Try again later.")]
    public void Load_ByCodeOrKind_IsAFixedMessageNeverTheServerText(string code, ErrorType type, string expected)
    {
        var error = AdminMessages.Load([new ApiError(code, "SERVER TEXT with details", type)]);

        Assert.Equal(expected, error.Message);
        Assert.Equal(ErrorType.FAILURE, error.Type);
    }
}
