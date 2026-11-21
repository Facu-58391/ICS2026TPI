using Dsw2025Tpi.Api;
using Dsw2025Tpi.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dsw2025Tpi.IntegrationTests;

public sealed class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    // EnsureCreated initializes each schema in its own SQLite database.
    private readonly SqliteConnection _applicationConnection = new("Data Source=:memory:");
    private readonly SqliteConnection _identityConnection = new("Data Source=:memory:");

    public async Task InitializeDatabasesAsync()
    {
        await _applicationConnection.OpenAsync();
        await _identityConnection.OpenAsync();

        await using var scope = Services.CreateAsyncScope();
        var applicationContext = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        var identityContext = scope.ServiceProvider.GetRequiredService<AuthenticateContext>();
        await applicationContext.Database.EnsureCreatedAsync();
        await identityContext.Database.EnsureCreatedAsync();
    }

    public HttpClient CreateApiClient() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", "integration-tests-only-signing-key-not-for-production");
        builder.UseSetting("DatabaseInitialization:EnableAutoSeeding", "false");
        builder.UseSetting("DatabaseInitialization:EnableRoleInitialization", "false");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<Dsw2025TpiContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<Dsw2025TpiContext>>();
            services.RemoveAll<DbContextOptions<AuthenticateContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AuthenticateContext>>();

            services.AddDbContext<Dsw2025TpiContext>(options =>
                options.UseSqlite(_applicationConnection));
            services.AddDbContext<AuthenticateContext>(options =>
                options.UseSqlite(_identityConnection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _identityConnection.Dispose();
            _applicationConnection.Dispose();
        }
    }
}
