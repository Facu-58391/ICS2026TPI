using Dsw2025Tpi.Api.Configurations;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Data.Seeding;
using Dsw2025Tpi.Domain.Entities;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dsw2025Tpi.UnitTests.Initialization;

public sealed class DatabaseInitializationTests
{
    [Fact]
    public void DatabaseInitializationOptions_WhenOmitted_DefaultsBothFlagsToFalse()
    {
        var options = new DatabaseInitializationOptions();

        Assert.False(options.EnableAutoSeeding);
        Assert.False(options.EnableRoleInitialization);
    }

    [Fact]
    public async Task InitializeDatabaseAsync_WhenBothFlagsAreDisabled_DoesNotResolveDatabaseServices()
    {
        await using var app = await InitializationApp.CreateAsync();

        await app.WebApp.InitializeDatabaseAsync();
    }

    [Fact]
    public async Task InitializeDatabaseAsync_WhenOnlySeedingIsEnabled_SeedsWithoutInitializingRoles()
    {
        await using var app = await InitializationApp.CreateAsync(enableSeeding: true);

        await app.WebApp.InitializeDatabaseAsync();

        await using var scope = app.WebApp.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        Assert.Single(await context.Customers.ToListAsync());
    }

    [Fact]
    public async Task InitializeDatabaseAsync_WhenOnlyRolesAreEnabled_CreatesRolesWithoutSeeding()
    {
        await using var app = await InitializationApp.CreateAsync(enableRoles: true);

        await app.WebApp.InitializeDatabaseAsync();

        await using var scope = app.WebApp.Services.CreateAsyncScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True(await roleManager.RoleExistsAsync("Admin"));
    }

    [Fact]
    public async Task InitializeDatabaseAsync_WhenBothFlagsAreEnabled_IsIdempotent()
    {
        await using var app = await InitializationApp.CreateAsync(enableSeeding: true, enableRoles: true);

        await app.WebApp.InitializeDatabaseAsync();
        await app.WebApp.InitializeDatabaseAsync();

        await using var scope = app.WebApp.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.Single(await context.Customers.ToListAsync());
        Assert.True(await roleManager.RoleExistsAsync("Admin"));
    }

    [Fact]
    public async Task InitializeDatabaseAsync_WhenRoleCreationFails_ThrowsWithIdentityErrors()
    {
        await using var app = await InitializationApp.CreateAsync(enableRoles: true, roles: [""]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.WebApp.InitializeDatabaseAsync());

        Assert.Contains("Could not create role", exception.Message);
    }

    private sealed class InitializationApp : IAsyncDisposable
    {
        private readonly SqliteConnection _applicationConnection;
        private readonly SqliteConnection _identityConnection;

        public WebApplication WebApp { get; }

        private InitializationApp(
            WebApplication webApp,
            SqliteConnection applicationConnection,
            SqliteConnection identityConnection)
        {
            WebApp = webApp;
            _applicationConnection = applicationConnection;
            _identityConnection = identityConnection;
        }

        public static async Task<InitializationApp> CreateAsync(
            bool enableSeeding = false,
            bool enableRoles = false,
            string[]? roles = null)
        {
            var applicationConnection = new SqliteConnection("Data Source=:memory:");
            var identityConnection = new SqliteConnection("Data Source=:memory:");
            await applicationConnection.OpenAsync();
            await identityConnection.OpenAsync();

            var builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseInitialization:EnableAutoSeeding"] = enableSeeding.ToString(),
                ["DatabaseInitialization:EnableRoleInitialization"] = enableRoles.ToString()
            });
            foreach (var (role, index) in (roles ?? ["Admin", "Client"]).Select((role, index) => (role, index)))
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"Roles:{index}"] = role
                });
            }

            if (enableSeeding)
            {
                builder.Services.AddDbContext<Dsw2025TpiContext>(options => options.UseSqlite(applicationConnection));
                builder.Services.AddScoped<DatabaseSeeder>();
                builder.Services.AddSingleton<ISeedDataReader, TestSeedDataReader>();
            }

            if (enableRoles)
            {
                builder.Services.AddDbContext<AuthenticateContext>(options => options.UseSqlite(identityConnection));
                builder.Services
                    .AddIdentity<IdentityUser, IdentityRole>()
                    .AddEntityFrameworkStores<AuthenticateContext>();
            }

            var app = builder.Build();
            await using (var scope = app.Services.CreateAsyncScope())
            {
                if (enableSeeding)
                {
                    await scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>().Database.EnsureCreatedAsync();
                }

                if (enableRoles)
                {
                    await scope.ServiceProvider.GetRequiredService<AuthenticateContext>().Database.EnsureCreatedAsync();
                }
            }

            return new InitializationApp(app, applicationConnection, identityConnection);
        }

        public async ValueTask DisposeAsync()
        {
            await WebApp.DisposeAsync();
            await _applicationConnection.DisposeAsync();
            await _identityConnection.DisposeAsync();
        }
    }

    private sealed class TestSeedDataReader : ISeedDataReader
    {
        private static readonly Guid CustomerId = Guid.Parse("8ee65b9a-6746-4401-a885-09a9f7c67ed4");
        private static readonly Guid ProductId = Guid.Parse("b6e2e2c2-7e2a-4e2e-9b2a-1c2e2e2e2e2e");
        private static readonly Guid OrderId = Guid.Parse("c9d8e726-5a4b-3c2c-1e0f-9a8b7c6d5e2f");

        public IReadOnlyList<T> ReadList<T>(string fileName) => typeof(T) switch
        {
            var type when type == typeof(Customer) => (IReadOnlyList<T>)(object)new[]
            {
                new Customer
                {
                    Id = CustomerId,
                    Name = "Test Customer",
                    Email = "test@example.com",
                    PhoneNumber = "555-0100"
                }
            },
            var type when type == typeof(Product) => (IReadOnlyList<T>)(object)new[]
            {
                new Product("SKU-1", "INT-1", "Test Product", "", 10, 5)
                {
                    Id = ProductId
                }
            },
            var type when type == typeof(Order) => (IReadOnlyList<T>)(object)new[]
            {
                new Order
                {
                    Id = OrderId,
                    CustomerId = CustomerId,
                    ShippingAddress = "Shipping",
                    BillingAddress = "Billing",
                    Date = DateTime.UtcNow,
                    TotalAmount = 10
                }
            },
            var type when type == typeof(OrderItem) => (IReadOnlyList<T>)(object)new[]
            {
                new OrderItem
                {
                    Id = Guid.Parse("c3333333-3333-3333-3333-333333333333"),
                    OrderId = OrderId,
                    ProductId = ProductId,
                    Quantity = 1,
                    Price = 10
                }
            },
            _ => Array.Empty<T>()
        };
    }
}