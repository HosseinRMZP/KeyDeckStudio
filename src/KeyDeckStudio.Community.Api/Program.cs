using System.Net;
using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateSlimBuilder(args);
var listener = CommunityApiListenerConfigurationLoader.Load(builder.Configuration);
if (!listener.IsValid)
{
    throw new InvalidOperationException("Community API listener configuration is invalid.");
}

builder.WebHost.ConfigureKestrel(
    options =>
    {
        CommunityApiKestrelLimits.Apply(options);
        options.Listen(
            IPAddress.Loopback,
            listener.Port,
            listenOptions => listenOptions.Protocols = HttpProtocols.Http1);
    });

var app = builder.Build();
var configuration = CommunityApiIdentityConfigurationLoader.Load(builder.Configuration);
var evidence = await CommunityApiRuntimeReadinessReader.ReadAsync(
    UnavailableCommunityApiRuntimeReadinessSource.Instance,
    TimeSpan.FromSeconds(1),
    CancellationToken.None);
var effectiveReadiness = CommunityApiRuntimeReadinessComposer.Compose(
    configuration,
    evidence,
    DateTimeOffset.UtcNow);
var readiness = IdentityStartupGate.Evaluate(effectiveReadiness.Configuration);

app.UseMiddleware<CommunityApiResponseHardeningMiddleware>();

app.MapGet(
    "/health/live",
    (HttpContext context) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Json(new { status = "live" });
    });

app.MapGet(
    "/health/ready",
    (HttpContext context) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        return readiness.IsReady
            ? Results.Json(new { status = "ready" })
            : Results.Json(
                new { status = "unavailable" },
                statusCode: StatusCodes.Status503ServiceUnavailable);
    });

app.MapGet(
    "/v1/capabilities",
    () => Results.Json(CommunityApiPublicCapabilityDocument.Disabled));

CommunityApiEndpointManifest.Validate(
    ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints));

app.Run();
