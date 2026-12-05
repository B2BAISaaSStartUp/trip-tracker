using AngleSharp.Html.Parser;

namespace TripTracker.Web.Tests;

/// <summary>
/// The address of a shared trip holds its share token. What a browser then sends to other sites cannot be tested here;
/// this holds the start page to the policy that decides it.
/// </summary>
public class ReferrerPolicyTests
{
    [Fact]
    public void StartPage_ReferrerPolicy_TellsOtherSitesOnlyTheOrigin()
    {
        var html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StartPage", "index.html"));

        var page = new HtmlParser().ParseDocument(html);

        var policy = Assert.Single(page.QuerySelectorAll("head meta[name=referrer]"));
        Assert.Equal("strict-origin-when-cross-origin", policy.GetAttribute("content"));
        Assert.Empty(page.QuerySelectorAll("[referrerpolicy]"));
    }
}
