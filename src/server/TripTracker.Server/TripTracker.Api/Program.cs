using TripTracker.Administration;
using TripTracker.Administration.Contracts;
using TripTracker.Api.Adapters;
using TripTracker.Api.Cors;
using TripTracker.Api.Health;
using TripTracker.Api.Hosting;
using TripTracker.Api.Hooks;
using TripTracker.Identity;
using TripTracker.Markers;
using TripTracker.Markers.Contracts;
using TripTracker.Photos;
using TripTracker.Photos.Contracts;
using TripTracker.Profile;
using TripTracker.Profile.Contracts;
using TripTracker.SharedKernel.TripTracker.Core;
using TripTracker.SharedKernel.TripTracker.Framework;
using TripTracker.SharedKernel.TripTracker.Framework.EndpointResults;
using TripTracker.SharedKernel.TripTracker.Framework.Middlewares;
using TripTracker.Tracking;
using TripTracker.Trips;
using TripTracker.Trips.Contracts;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = context =>
            ModelStateToEnvelopeMapper.ToBadRequest(context.ModelState));
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddAuthorization();

// First among the hosted services, so that the tables exist before the first administrator is created.
builder.Services.AddDatabaseMigration(builder.Configuration);
builder.Services.AddTripsModule(builder.Configuration);
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddPhotosModule(builder.Configuration);
builder.Services.AddTrackingModule(builder.Configuration);
builder.Services.AddMarkersModule(builder.Configuration);
builder.Services.AddProfileModule(builder.Configuration);
builder.Services.AddAdministrationModule(builder.Configuration);
builder.Services.AddWebClientCors(builder.Configuration);
builder.Services.AddHealthEndpoint(builder.Configuration);

// The profile shows data that Identity and Trips own (FR-05). These adapters keep the modules independent.
builder.Services.AddScoped<IProfileAccount, IdentityProfileAccount>();
builder.Services.AddScoped<ITripCountSource, TripsTripCountSource>();

// The admin statistics include storage that Photos knows about (FR-21).
builder.Services.AddScoped<IStorageStatisticsSource, PhotosStorageStatisticsSource>();

// Deleting a trip also deletes its photos (FR-07).
builder.Services.AddScoped<ITripDeletionHook, PhotoTripDeletionHook>();

// Deleting a trip also deletes its route (FR-07).
builder.Services.AddScoped<ITripDeletionHook, TrackingTripDeletionHook>();

// Deleting a trip also deletes its markers (FR-07).
builder.Services.AddScoped<ITripDeletionHook, MarkersTripDeletionHook>();

// A photo can be attached only to a marker of its own trip (FR-16).
builder.Services.AddScoped<IMarkerCheck, MarkersMarkerCheck>();

// Deleting a marker keeps its photos in the trip gallery.
builder.Services.AddScoped<IMarkerDeletionHook, PhotoMarkerDeletionHook>();

var app = builder.Build();

app.UseExceptionMiddleware();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Before HTTPS redirection and authentication: a preflight request must not be redirected and carries no token,
// and 401 responses need the CORS headers too, or the web client cannot read them.
app.UseCors(WebClientCors.PolicyName);

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthEndpoint();

app.Run();
