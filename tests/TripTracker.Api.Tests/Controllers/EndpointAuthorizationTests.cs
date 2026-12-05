using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using TripTracker.Api.Controllers;
using TripTracker.Api.Tests.Support;

namespace TripTracker.Api.Tests.Controllers;

/// <summary>
/// Every controller action of the API says who may call it, and the ones open to guests are written down here. The
/// actions are those MVC itself routes to; their attributes are read from the action and its controller. Endpoints
/// that are mapped without a controller, such as <c>/health</c>, are not covered.
/// </summary>
public class EndpointAuthorizationTests
{
    // Written out on purpose, never derived from the code: an endpoint that opens to guests must fail the test below
    // until somebody adds it here.
    private static readonly string[] OpenToGuests =
    [
        "GET api/Trips/shared/{shareToken}",
        "GET api/trips/{tripId:guid}/markers",
        "GET api/trips/{tripId:guid}/photos",
        "GET api/trips/{tripId:guid}/photos/{photoId:guid}/file",
        "GET api/trips/{tripId:guid}/photos/{photoId:guid}/thumbnail",
        "GET api/trips/{tripId:guid}/track",
        "GET api/trips/{tripId:guid}/track/summary",
        "POST api/Auth/google",
        "POST api/Auth/login",
        "POST api/Auth/logout",
        "POST api/Auth/refresh",
        "POST api/Auth/register",
    ];

    private static readonly System.Reflection.Assembly Api = typeof(TripsController).Assembly;

    [Fact]
    public async Task Actions_AreReadFromEveryControllerOfTheApi()
    {
        var controllers = Api.GetTypes()
            .Where(type => !type.IsAbstract && type.IsAssignableTo(typeof(ControllerBase)))
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal);

        var withActions = (await ActionsAsync())
            .Select(action => action.ControllerTypeInfo.Name)
            .Distinct()
            .Order(StringComparer.Ordinal);

        Assert.Equal(controllers, withActions);
    }

    [Fact]
    public async Task EveryAction_HasAnExplicitAuthorizeOrAllowAnonymous()
    {
        var silent = (await ActionsAsync())
            .Where(action => !Attributes(action).Any(a => a is IAuthorizeData or IAllowAnonymous))
            .Select(action => action.DisplayName);

        Assert.Empty(silent);
    }

    [Fact]
    public async Task Actions_OpenToGuests_AreExactlyTheListedOnes()
    {
        // As ASP.NET Core decides it: AllowAnonymous anywhere wins over Authorize, and without either, with no
        // fallback policy, a guest gets in.
        var open = (await ActionsAsync())
            .Where(action => Attributes(action).Any(a => a is IAllowAnonymous)
                || !Attributes(action).Any(a => a is IAuthorizeData))
            .SelectMany(Endpoints)
            .Order(StringComparer.Ordinal);

        Assert.Equal(OpenToGuests.Order(StringComparer.Ordinal), open);
    }

    private static async Task<IReadOnlyList<ControllerActionDescriptor>> ActionsAsync()
    {
        using var host = await ApiTestHost.StartAsync(_ => { });

        return host.Services.GetRequiredService<IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>()
            .Where(action => action.ControllerTypeInfo.Assembly == Api)
            .ToList();
    }

    private static IEnumerable<object> Attributes(ControllerActionDescriptor action) =>
        action.ControllerTypeInfo.GetCustomAttributes(inherit: true)
            .Concat(action.MethodInfo.GetCustomAttributes(inherit: true));

    private static IEnumerable<string> Endpoints(ControllerActionDescriptor action)
    {
        var methods = action.ActionConstraints?.OfType<HttpMethodActionConstraint>()
            .SelectMany(constraint => constraint.HttpMethods)
            .ToList();

        return (methods is { Count: > 0 } ? methods : ["ANY"])
            .Select(method => $"{method} {action.AttributeRouteInfo?.Template}");
    }
}
