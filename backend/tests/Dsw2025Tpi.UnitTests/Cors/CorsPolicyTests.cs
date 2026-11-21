using Dsw2025Tpi.Api.Configurations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dsw2025Tpi.UnitTests.Cors;

public class CorsPolicyTests
{
    private const string AllowedOrigin = "http://localhost:5173";

    [Fact]
    public async Task PreflightFromConfiguredOriginReturnsCorsHeaders()
    {
        using var services = CreateServices(AllowedOrigin);
        var context = CreatePreflightContext(services, AllowedOrigin);

        await CreateCorsPipeline(services)(context);

        Assert.Equal(AllowedOrigin, context.Response.Headers.AccessControlAllowOrigin);
        Assert.Equal("true", context.Response.Headers.AccessControlAllowCredentials);
        Assert.Contains("POST", context.Response.Headers.AccessControlAllowMethods.ToString());
    }

    [Fact]
    public async Task PreflightFromUnconfiguredOriginDoesNotReturnAllowOriginHeader()
    {
        using var services = CreateServices(AllowedOrigin);
        var context = CreatePreflightContext(services, "https://untrusted.example");

        await CreateCorsPipeline(services)(context);

        Assert.False(context.Response.Headers.ContainsKey("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task RequestWithoutOriginContinuesWhenNoOriginsAreConfigured()
    {
        using var services = CreateServices();
        var context = new DefaultHttpContext
        {
            RequestServices = services
        };
        var endpointReached = false;
        var pipeline = CreateCorsPipeline(services, () => endpointReached = true);

        await pipeline(context);

        Assert.True(endpointReached);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("https://example.com/")]
    [InlineData("https://example.com/api")]
    public void InvalidConfiguredOriginThrows(string origin)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = origin
            })
            .Build();

        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddConfiguredCors(configuration));
    }

    private static ServiceProvider CreateServices(string? allowedOrigin = null)
    {
        var settings = new Dictionary<string, string?>();
        if (allowedOrigin is not null)
        {
            settings["Cors:AllowedOrigins:0"] = allowedOrigin;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddConfiguredCors(configuration);

        return services.BuildServiceProvider();
    }

    private static HttpContext CreatePreflightContext(IServiceProvider services, string origin)
    {
        var context = new DefaultHttpContext
        {
            RequestServices = services
        };
        context.Request.Method = HttpMethods.Options;
        context.Request.Headers.Origin = origin;
        context.Request.Headers.AccessControlRequestMethod = HttpMethods.Post;
        context.Request.Headers.AccessControlRequestHeaders = "content-type,authorization";

        return context;
    }

    private static RequestDelegate CreateCorsPipeline(IServiceProvider services, Action? onNext = null)
    {
        var app = new ApplicationBuilder(services);
        app.UseCors("ConfiguredOrigins");
        app.Run(_ =>
        {
            onNext?.Invoke();
            return Task.CompletedTask;
        });

        return app.Build();
    }
}