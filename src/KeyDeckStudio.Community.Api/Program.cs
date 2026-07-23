using KeyDeckStudio.Community.Api;
using KeyDeckStudio.Identity;

var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

var app = builder.Build();
var configuration = CommunityApiIdentityConfigurationLoader.Load(builder.Configuration);
var effectiveReadiness = CommunityApiRuntimeReadinessComposer.Compose(
    configuration,
    CommunityApiRuntimeReadinessEvidence.Unavailable,
    DateTimeOffset.UtcNow);
var readiness = IdentityStartupGate.Evaluate(effectiveReadiness.Configuration);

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

app.Run();
