using System.Net;
using System.Security.Cryptography;
using Dsw2025Tpi.Api;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Domain.Entities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dsw2025Tpi.EndToEndTests;

internal sealed class EndToEndApplication : IAsyncDisposable
{
    private readonly SqliteConnection _applicationDatabase = new("Data Source=:memory:");
    private readonly SqliteConnection _identityDatabase = new("Data Source=:memory:");
    private WebApplication? _application;

    public async Task<HttpClient> StartAsync(Product product)
    {
        await _applicationDatabase.OpenAsync();
        await _identityDatabase.OpenAsync();

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = "Testing"
        });
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Dsw2025Tpi"] = null,
            ["DatabaseInitialization:EnableAutoSeeding"] = "false",
            ["DatabaseInitialization:EnableRoleInitialization"] = "false",
            ["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Jwt:Issuer"] = "Dsw2025Tpi.EndToEndTests",
            ["Jwt:Audience"] = "Dsw2025Tpi.EndToEndTests",
            ["Jwt:ExpireInMinutes"] = "5",
            ["Roles:0"] = "Client"
        });

        _application = await Program.CreateApplicationAsync(builder, ConfigureDatabases);
        await SeedAsync(_application.Services, product);
        await _application.StartAsync();

        var server = _application.Services.GetRequiredService<IServer>();
        var address = server.Features.Get<IServerAddressesFeature>()!.Addresses.Single();

        return new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false })
        {
            BaseAddress = new Uri(address),
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    private void ConfigureDatabases(IServiceCollection services)
    {
        services.RemoveAll<DbContextOptions<Dsw2025TpiContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<Dsw2025TpiContext>>();
        services.RemoveAll<DbContextOptions<AuthenticateContext>>();
        services.RemoveAll<IDbContextOptionsConfiguration<AuthenticateContext>>();

        services.AddDbContext<Dsw2025TpiContext>(options => options.UseSqlite(_applicationDatabase));
        services.AddDbContext<AuthenticateContext>(options => options.UseSqlite(_identityDatabase));
    }

    private static async Task SeedAsync(IServiceProvider services, Product product)
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        var identity = scope.ServiceProvider.GetRequiredService<AuthenticateContext>();
        await database.Database.EnsureCreatedAsync();
        await identity.Database.EnsureCreatedAsync();

        database.Products.Add(product);
        await database.SaveChangesAsync();

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var result = await roles.CreateAsync(new IdentityRole("Client"));
        Assert.True(
            result.Succeeded,
            string.Join(Environment.NewLine, result.Errors.Select(error => error.Description)));
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_application is not null)
            {
                await _application.DisposeAsync();
            }
        }
        finally
        {
            await _identityDatabase.DisposeAsync();
            await _applicationDatabase.DisposeAsync();
        }
    }
}
