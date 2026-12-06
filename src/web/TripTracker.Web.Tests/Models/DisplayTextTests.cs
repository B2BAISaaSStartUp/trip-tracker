using TripTracker.Web.Models;

namespace TripTracker.Web.Tests.Models;

public class DisplayTextTests
{
    [Theory]
    [InlineData(30, "under 1 min")]
    [InlineData(720, "12 min")]
    [InlineData(3_600, "1 h")]
    [InlineData(5_700, "1 h 35 min")]
    [InlineData(172_800, "2 d")]
    [InlineData(183_600, "2 d 3 h")]
    public void RecordedTime_Seconds_IsWordedLikeTheMobileApp(long seconds, string expected)
    {
        Assert.Equal(expected, DisplayText.RecordedTime(seconds));
    }

    [Theory]
    [InlineData(0, "0.00 km")]
    [InlineData(0.456, "0.46 km")]
    [InlineData(1234.5, "1234.50 km")]
    public void Distance_Kilometers_HasTwoDecimalsAndAPoint(double kilometers, string expected)
    {
        Assert.Equal(expected, DisplayText.Distance(kilometers));
    }

    [Fact]
    public void Date_Moment_IsTheUtcDayWhateverTheOffset()
    {
        // 23:30 at UTC-5 is already the next day in UTC.
        var moment = new DateTimeOffset(2026, 11, 1, 23, 30, 0, TimeSpan.FromHours(-5));

        Assert.Equal("2 Nov 2026", DisplayText.Date(moment));
    }

    [Fact]
    public void ShortId_Guid_IsItsFirstEightCharacters()
    {
        Assert.Equal("6f0c1e4a", DisplayText.ShortId(Guid.Parse("6f0c1e4a-3b7d-4c52-9a1e-8d2f5b7c9e10")));
    }
}
