using System.Text.Json;
using TripTracker.Markers.Tests.Fakes;
using TripTracker.SharedKernel.TripTracker.Markers;
using TripTracker.SharedKernel.TripTracker.SharedKernel;

namespace TripTracker.Markers.Tests.Application;

/// <summary>
/// FR-14 as the clients see it: the JSON body goes through the same serializer settings as ASP.NET Core
/// (<see cref="JsonSerializerDefaults.Web"/>), then through the real service. A body that cannot be read becomes
/// a model state error, which the API answers with 400.
/// </summary>
public class MarkerContractTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly MarkersTestBed _bed = new();

    private static string Body(string category, string visitDate = "null") =>
        $$"""
        {"title":"Old Town","description":null,"category":"{{category}}","latitude":50.45,"longitude":30.52,"visitDate":{{visitDate}}}
        """;

    private static CreateMarkerRequest Read(string json) =>
        JsonSerializer.Deserialize<CreateMarkerRequest>(json, Web)!;

    [Fact]
    public async Task Create_WithVisitDate_SavesItAndReturnsItAsDate()
    {
        var request = Read(Body("Landmark", "\"2026-07-14\""));

        var created = await _bed.Service.CreateAsync(MarkersTestBed.Trip, request, CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(new DateOnly(2026, 7, 14), created.Value.VisitDate);
        Assert.Equal(new DateOnly(2026, 7, 14), _bed.Repository.All.Single().VisitDate);
        Assert.Contains("\"visitDate\":\"2026-07-14\"", JsonSerializer.Serialize(created.Value, Web));
    }

    [Fact]
    public async Task Create_WithoutVisitDate_ReturnsNull()
    {
        var request = Read("""{"title":"Old Town","category":"Other","latitude":50.45,"longitude":30.52}""");

        var created = await _bed.Service.CreateAsync(MarkersTestBed.Trip, request, CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Null(created.Value.VisitDate);
        Assert.Contains("\"visitDate\":null", JsonSerializer.Serialize(created.Value, Web));
    }

    [Theory]
    [InlineData("Lodging", MarkerCategory.Lodging)]
    [InlineData("Food", MarkerCategory.Food)]
    [InlineData("Landmark", MarkerCategory.Landmark)]
    [InlineData("Nature", MarkerCategory.Nature)]
    [InlineData("Other", MarkerCategory.Other)]
    public async Task Create_WithEachFr14Category_IsAcceptedAndSentBackAsName(string name, MarkerCategory expected)
    {
        var created = await _bed.Service.CreateAsync(MarkersTestBed.Trip, Read(Body(name)), CancellationToken.None);

        Assert.True(created.IsSuccess);
        Assert.Equal(expected, created.Value.Category);
        Assert.Contains($"\"category\":\"{name}\"", JsonSerializer.Serialize(created.Value, Web));
    }

    // Transport is not in FR-14; Sight and Accommodation were the old names. All of them are now unknown.
    [Theory]
    [InlineData("Transport")]
    [InlineData("Sight")]
    [InlineData("Accommodation")]
    public void Create_WithCategoryOutsideFr14_CannotBeRead(string name)
    {
        Assert.Throws<JsonException>(() => Read(Body(name)));
    }

    [Fact]
    public void Create_WithVisitDateInAnotherFormat_CannotBeRead()
    {
        Assert.Throws<JsonException>(() => Read(Body("Food", "\"14.07.2026\"")));
    }

    [Fact]
    public async Task Create_WithNulInTitle_IsAValidationErrorAndNothingIsStored()
    {
        var request = Read("""{"title":"Old\u0000Town","category":"Food","latitude":50.45,"longitude":30.52}""");

        var result = await _bed.Service.CreateAsync(MarkersTestBed.Trip, request, CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.invalid");
        Assert.Empty(_bed.Repository.All);
    }

    [Fact]
    public async Task Update_WithNulInDescription_IsAValidationError()
    {
        var created = await _bed.CreateAsync();
        var update = new UpdateMarkerRequest("Cafe", "Meet\0here", MarkerCategory.Food, 49.84, 24.03);

        var result = await _bed.Service.UpdateAsync(MarkersTestBed.Trip, created.Value.Id, update, CancellationToken.None);

        ErrorAssert.Fails(result, ErrorType.VALIDATION, "value.is.invalid");
        Assert.Equal("Old Town", _bed.Repository.All.Single().Title.Value);
    }
}
