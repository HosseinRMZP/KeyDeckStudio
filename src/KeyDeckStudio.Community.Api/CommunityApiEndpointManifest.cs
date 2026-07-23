using Microsoft.AspNetCore.Routing;

namespace KeyDeckStudio.Community.Api;

/// <summary>Fails startup unless the disabled host contains exactly its reviewed public surface.</summary>
public static class CommunityApiEndpointManifest
{
    private static readonly HashSet<string> AllowedRoutes = new(StringComparer.Ordinal)
    {
        "/health/live",
        "/health/ready",
        "/v1/capabilities",
    };

    /// <summary>Validates exact route shape and HTTP methods before the listener runs.</summary>
    /// <param name="endpoints">The final endpoint collection.</param>
    public static void Validate(IEnumerable<Endpoint> endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var materialized = endpoints.ToArray();
        if (materialized.Length != AllowedRoutes.Count)
        {
            throw InvalidManifest();
        }

        var observedRoutes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var endpoint in materialized)
        {
            if (endpoint is not RouteEndpoint routeEndpoint ||
                routeEndpoint.RoutePattern.RawText is not { } route ||
                !AllowedRoutes.Contains(route) ||
                !observedRoutes.Add(route))
            {
                throw InvalidManifest();
            }

            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods;
            if (methods is null ||
                methods.Count != 1 ||
                !string.Equals(methods[0], HttpMethods.Get, StringComparison.Ordinal))
            {
                throw InvalidManifest();
            }
        }
    }

    private static InvalidOperationException InvalidManifest() =>
        new("Community API endpoint manifest is invalid.");
}
