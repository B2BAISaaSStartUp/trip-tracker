using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace TripTracker.Api.Tests.Support;

/// <summary>One request to a controller that is called directly, and what the client would receive for it.</summary>
internal sealed class ControllerExchange : IDisposable
{
    private readonly ServiceProvider _services = new ServiceCollection().AddLogging().BuildServiceProvider();
    private readonly MemoryStream _body = new();

    public ControllerExchange()
    {
        Context = new DefaultHttpContext { RequestServices = _services };
        Context.Response.Body = _body;
    }

    public DefaultHttpContext Context { get; }

    public T Attach<T>(T controller)
        where T : ControllerBase
    {
        controller.ControllerContext = new ControllerContext { HttpContext = Context };
        return controller;
    }

    public async Task<ClientAnswer> ExecuteAsync(IResult result)
    {
        await result.ExecuteAsync(Context);
        return new ClientAnswer(Context.Response.StatusCode, _body.ToArray(), Context.Response.Headers);
    }

    public void Dispose() => _services.Dispose();
}

/// <summary>Status, body and headers of a response.</summary>
internal sealed record ClientAnswer(int Status, byte[] Bytes, IHeaderDictionary Headers)
{
    /// <summary>The body read as text.</summary>
    public string Body => Encoding.UTF8.GetString(Bytes);

    /// <summary>The <c>result</c> of a successful envelope.</summary>
    public JsonElement Result => Envelope().GetProperty("result");

    /// <summary>The code of the only error of a failed envelope.</summary>
    public string ErrorCode => Assert.Single(Envelope().GetProperty("errors").EnumerateArray())
        .GetProperty("code").GetString()!;

    private JsonElement Envelope()
    {
        using var json = JsonDocument.Parse(Body);
        return json.RootElement.Clone();
    }
}
