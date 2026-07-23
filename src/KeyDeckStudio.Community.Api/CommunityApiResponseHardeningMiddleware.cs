namespace KeyDeckStudio.Community.Api;

/// <summary>Applies deterministic safe headers and generic handling outside the health surface.</summary>
public sealed class CommunityApiResponseHardeningMiddleware(RequestDelegate next)
{
    private const string NotFoundBody = """{"status":"not_found"}""";

    /// <summary>Runs the reviewed response policy.</summary>
    /// <param name="context">The current HTTP context.</param>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Response.OnStarting(
            static state =>
            {
                ApplySecurityHeaders((HttpResponse)state);
                return Task.CompletedTask;
            },
            context.Response);

        if (HasRequestBody(context.Request))
        {
            await WriteNotFoundAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);

        if (context.Response.HasStarted ||
            context.Response.StatusCode is not (StatusCodes.Status404NotFound or
                StatusCodes.Status405MethodNotAllowed))
        {
            return;
        }

        await WriteNotFoundAsync(context).ConfigureAwait(false);
    }

    private static bool HasRequestBody(HttpRequest request) =>
        request.ContentLength is > 0 || request.Headers.TransferEncoding.Count > 0;

    private static async Task WriteNotFoundAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.Headers.Remove("Allow");
        context.Response.ContentType = "application/json; charset=utf-8";
        if (HttpMethods.IsHead(context.Request.Method))
        {
            context.Response.ContentLength = 0;
            return;
        }

        await context.Response.WriteAsync(NotFoundBody, context.RequestAborted)
            .ConfigureAwait(false);
    }

    private static void ApplySecurityHeaders(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store";
        response.Headers.Pragma = "no-cache";
        response.Headers.XContentTypeOptions = "nosniff";
        response.Headers.XFrameOptions = "DENY";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers.ContentSecurityPolicy =
            "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
    }
}
