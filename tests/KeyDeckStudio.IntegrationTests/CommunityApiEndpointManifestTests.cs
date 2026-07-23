using KeyDeckStudio.Community.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace KeyDeckStudio.IntegrationTests;

public sealed class CommunityApiEndpointManifestTests
{
    [Fact]
    public void ExactHealthGetSurfaceIsAccepted()
    {
        CommunityApiEndpointManifest.Validate(
        [
            Route("/health/live", HttpMethods.Get),
            Route("/health/ready", HttpMethods.Get),
            Route("/v1/capabilities", HttpMethods.Get),
        ]);
    }

    [Theory]
    [MemberData(nameof(InvalidManifests))]
    public void AnyUnreviewedManifestFailsClosed(Endpoint[] endpoints)
    {
        Assert.Throws<InvalidOperationException>(() =>
            CommunityApiEndpointManifest.Validate(endpoints));
    }

    public static TheoryData<Endpoint[]> InvalidManifests() =>
        new()
        {
            Array.Empty<Endpoint>(),
            new Endpoint[] { Route("/health/live", HttpMethods.Get) },
            new Endpoint[]
            {
                Route("/health/live", HttpMethods.Get),
                Route("/health/live", HttpMethods.Get),
                Route("/v1/capabilities", HttpMethods.Get),
            },
            new Endpoint[]
            {
                Route("/health/live", HttpMethods.Get),
                Route("/health/ready", HttpMethods.Get),
                Route("/v1/auth/start", HttpMethods.Get),
            },
            new Endpoint[]
            {
                Route("/health/live", HttpMethods.Get),
                Route("/health/ready", HttpMethods.Post),
                Route("/v1/capabilities", HttpMethods.Get),
            },
            new Endpoint[]
            {
                Route("/health/live", HttpMethods.Get),
                Route("/health/ready", HttpMethods.Get, HttpMethods.Head),
                Route("/v1/capabilities", HttpMethods.Get),
            },
            new Endpoint[]
            {
                Route("/health/{state}", HttpMethods.Get),
                Route("/health/ready", HttpMethods.Get),
                Route("/v1/capabilities", HttpMethods.Get),
            },
            new Endpoint[]
            {
                Route("/health/live", HttpMethods.Get),
                Route("/health/ready", HttpMethods.Get),
                new Endpoint(
                    _ => Task.CompletedTask,
                    EndpointMetadataCollection.Empty,
                    "non-route"),
            },
            new Endpoint[]
            {
                Route("/health/live", HttpMethods.Get),
                Route("/health/ready", HttpMethods.Get),
                Route("/v1/capabilities", HttpMethods.Get),
                Route("/extra", HttpMethods.Get),
            },
        };

    private static RouteEndpoint Route(string pattern, params string[] methods)
    {
        var builder = new RouteEndpointBuilder(
            _ => Task.CompletedTask,
            RoutePatternFactory.Parse(pattern),
            order: 0);
        builder.Metadata.Add(new HttpMethodMetadata(methods));
        return (RouteEndpoint)builder.Build();
    }
}
