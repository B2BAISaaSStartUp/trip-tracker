using System.Net;
using System.Text;

namespace TripTracker.Web.Tests.Fakes;

/// <summary>
/// Stands for the API: answers each request by calling <c>route</c> and remembers every request that reached it,
/// with the header it was sent with. What it sees is what would go over the network.
/// </summary>
internal sealed class RecordingHttpHandler : HttpMessageHandler
{
    private readonly Func<Uri, HttpResponseMessage> _route;

    public RecordingHttpHandler(Func<Uri, HttpResponseMessage> route)
    {
        _route = route;
    }

    /// <summary>Every request, in the order it arrived.</summary>
    public List<SentRequest> Requests { get; } = [];

    public static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Image(byte[] bytes, string mediaType = "image/jpeg") =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) { Headers = { ContentType = new(mediaType) } } };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (Requests)
        {
            Requests.Add(new SentRequest(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString()));
        }

        return Task.FromResult(_route(request.RequestUri!));
    }

    /// <summary>A request as it was sent: the method, the whole address and the <c>Authorization</c> header.</summary>
    public sealed record SentRequest(HttpMethod Method, Uri Uri, string? Authorization);
}
