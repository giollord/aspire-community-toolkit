// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.DependencyInjection;

using CommunityToolkit.Aspire.Testing;

namespace CommunityToolkit.Aspire.Hosting.Traefik.Tests;

/// <summary>
/// Covers how configuration problems are reported: all of them at once, without follow-on errors.
/// </summary>
public class TraefikValidationTests(ITestOutputHelper testOutputHelper)
{
    [Fact]
    public void EveryProblemIsReportedInOneException()
    {
        using var builder = TestDistributedApplicationBuilder.Create(testOutputHelper);

        var traefik = builder.AddTraefik("traefik");

        // An unknown certificate resolver and an unknown endpoint on one resource.
        builder.AddContainer("api", "image")
            .WithHttpEndpoint(targetPort: 8080)
            .WithTraefikRoute(traefik, route =>
            {
                route.Host = ReferenceExpression.Create($"api.dev.localhost");
                route.CertResolver = "missing";
            })
            .WithTraefikRoute(traefik, route =>
            {
                route.Host = ReferenceExpression.Create($"admin.dev.localhost");
                route.EndpointName = "admin";
            });

        // A TCP route to an entry point Traefik doesn't have, on another resource.
        builder.AddContainer("db", "image")
            .WithEndpoint(targetPort: 5432, name: "tcp")
            .WithTraefikTcpRoute(traefik, "postgres");

        using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => TraefikRoutingSubscriber.ApplyRoutes(app.Services.GetRequiredService<DistributedApplicationModel>(), isPublishMode: false));

        var lines = exception.Message.Split(Environment.NewLine);
        Assert.Equal("The Traefik configuration has 3 problems:", lines[0]);
        Assert.Collection(
            lines.Skip(1),
            line => Assert.Equal("- The Traefik HTTP route 'api' of resource 'api' uses the certificate resolver 'missing', which 'traefik' doesn't have. Add it with WithLetsEncrypt.", line),
            line => Assert.Equal("- Resource 'api' has no endpoint named 'admin' to route Traefik traffic to.", line),
            line => Assert.StartsWith("- The Traefik TCP route 'db' of resource 'db' uses the entry point 'postgres', which 'traefik' doesn't have.", line));
    }

    [Fact]
    public void ASingleProblemKeepsItsOwnMessage()
    {
        using var builder = TestDistributedApplicationBuilder.Create(testOutputHelper);

        var traefik = builder.AddTraefik("traefik");

        builder.AddContainer("api", "image")
            .WithHttpEndpoint(targetPort: 8080)
            .WithTraefikRoute(traefik, route =>
            {
                route.Host = ReferenceExpression.Create($"api.dev.localhost");
                route.EndpointName = "admin";
            });

        using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => TraefikRoutingSubscriber.ApplyRoutes(app.Services.GetRequiredService<DistributedApplicationModel>(), isPublishMode: false));
        Assert.Equal("Resource 'api' has no endpoint named 'admin' to route Traefik traffic to.", exception.Message);
    }

    [Fact]
    public void ARouteThatCantBeBuiltCausesNoFollowOnErrors()
    {
        using var builder = TestDistributedApplicationBuilder.Create(testOutputHelper);

        var traefik = builder.AddTraefik("traefik");

        // The error pages' route has no endpoint, so it isn't built. The middleware that serves them only needs it
        // declared, and must not report a missing route as well.
        var pages = builder.AddContainer("pages", "image")
            .WithHttpEndpoint(targetPort: 8080)
            .WithTraefikRoute(traefik, route =>
            {
                route.Host = ReferenceExpression.Create($"pages.dev.localhost");
                route.EndpointName = "missing";
            });

        var errors = traefik.AddErrorPages("errors", ["500-599"], pages);

        builder.AddContainer("api", "image")
            .WithHttpEndpoint(targetPort: 8080)
            .WithTraefikRoute(traefik, ReferenceExpression.Create($"api.dev.localhost"))
            .WithTraefikMiddleware(errors);

        using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => TraefikRoutingSubscriber.ApplyRoutes(app.Services.GetRequiredService<DistributedApplicationModel>(), isPublishMode: false));
        Assert.Equal("Resource 'pages' has no endpoint named 'missing' to route Traefik traffic to.", exception.Message);
    }

    [Fact]
    public void ErrorPagesWithoutADeclaredRouteAreStillReported()
    {
        using var builder = TestDistributedApplicationBuilder.Create(testOutputHelper);

        var traefik = builder.AddTraefik("traefik");

        var pages = builder.AddContainer("pages", "image")
            .WithHttpEndpoint(targetPort: 8080);

        var errors = traefik.AddErrorPages("errors", ["500-599"], pages);

        builder.AddContainer("api", "image")
            .WithHttpEndpoint(targetPort: 8080)
            .WithTraefikRoute(traefik, ReferenceExpression.Create($"api.dev.localhost"))
            .WithTraefikMiddleware(errors);

        using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => TraefikRoutingSubscriber.ApplyRoutes(app.Services.GetRequiredService<DistributedApplicationModel>(), isPublishMode: false));
        Assert.Equal("The Traefik middleware 'errors' serves error pages from 'pages', which has no route through 'traefik'. Call WithTraefikRoute on it.", exception.Message);
    }
}
