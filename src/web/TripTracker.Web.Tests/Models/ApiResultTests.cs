using TripTracker.SharedKernel.TripTracker.SharedKernel;
using TripTracker.Web.Models;

namespace TripTracker.Web.Tests.Models;

public class ApiResultTests
{
    [Fact]
    public void ApiResult_Failure_HasNoValue()
    {
        var result = ApiResult<string>.Failure([new ApiError("a.b", "message", ErrorType.FAILURE)]);

        Assert.False(result.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void ApiResult_FailureWithoutErrors_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => ApiResult<string>.Failure([]));
    }

    [Fact]
    public void ApiResultWithoutValue_Success_HasNoErrors()
    {
        var result = ApiResult.Success();

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void ApiResultWithoutValue_Failure_KeepsTheErrors()
    {
        var error = new ApiError("a.b", "message", ErrorType.CONFLICT);

        var result = ApiResult.Failure([error]);

        Assert.False(result.IsSuccess);
        Assert.Equal([error], result.Errors);
    }

    [Fact]
    public void ApiResultWithoutValue_FailureWithoutErrors_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => ApiResult.Failure([]));
    }
}
