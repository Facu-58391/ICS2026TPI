using Dsw2025Tpi.Data;
using Dsw2025Tpi.Data.Seeding;
using Dsw2025Tpi.Domain.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Dsw2025Tpi.UnitTests.Seeding;

public sealed class DatabaseSeederTests
{
    [Fact]
    public async Task SeedAsync_PersistsEntitiesInDependencyOrderAndIsIdempotent()
    {
        using var database = await SeedDatabase.CreateAsync();
        var seeder = database.CreateSeeder();

        await seeder.SeedAsync();
        await seeder.SeedAsync();

        Assert.Equal(1, await database.Context.Customers.CountAsync());
        Assert.Equal(1, await database.Context.Products.CountAsync());
        Assert.Equal(1, await database.Context.Orders.CountAsync());
        Assert.Equal(1, await database.Context.OrderItems.CountAsync());

        var order = await database.Context.Orders
            .Include(entity => entity.OrderItems)
            .SingleAsync(entity => entity.Id == Guid.Parse("c9d8e726-5a4b-3c2c-1e0f-9a8b7c6d5e2f"));
        Assert.Equal(Guid.Parse("8ee65b9a-6746-4401-a885-09a9f7c67ed4"), order.CustomerId);
        Assert.Single(order.OrderItems);
        Assert.Equal(
            Guid.Parse("b6e2e2c2-7e2a-4e2e-9b2a-1c2e2e2e2e2e"),
            order.OrderItems.Single().ProductId);
    }

    [Fact]
    public async Task SeedAsync_PreservesExistingUserData()
    {
        using var database = await SeedDatabase.CreateAsync();
        var customer = new Customer
        {
            Id = Guid.Parse("8ee65b9a-6746-4401-a885-09a9f7c67ed4"),
            Name = "Existing customer",
            Email = "existing@example.com",
            PhoneNumber = "123"
        };
        await database.Context.Customers.AddAsync(customer);
        await database.Context.SaveChangesAsync();

        await database.CreateSeeder().SeedAsync();

        Assert.Equal("Existing customer", (await database.Context.Customers.FindAsync(customer.Id))!.Name);
        Assert.Equal(1, await database.Context.Customers.CountAsync());
        Assert.Equal(1, await database.Context.Products.CountAsync());
    }

    [Fact]
    public async Task SeedAsync_InvalidJsonRollsBackEarlierSeedData()
    {
        using var database = await SeedDatabase.CreateAsync(invalidOrders: true);

        await Assert.ThrowsAsync<InvalidDataException>(() => database.CreateSeeder().SeedAsync());

        Assert.Empty(await database.Context.Customers.ToListAsync());
        Assert.Empty(await database.Context.Products.ToListAsync());
        Assert.Empty(await database.Context.Orders.ToListAsync());
    }

    private sealed class SeedDatabase : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly string _sourceDirectory;

        public Dsw2025TpiContext Context { get; }

        private SeedDatabase(SqliteConnection connection, string sourceDirectory, Dsw2025TpiContext context)
        {
            _connection = connection;
            _sourceDirectory = sourceDirectory;
            Context = context;
        }

        public static async Task<SeedDatabase> CreateAsync(bool invalidOrders = false)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<Dsw2025TpiContext>()
                .UseSqlite(connection)
                .Options;
            var context = new Dsw2025TpiContext(options);
            await context.Database.EnsureCreatedAsync();

            var sourceDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(sourceDirectory);
            WriteSeedFiles(sourceDirectory, invalidOrders);
            return new SeedDatabase(connection, sourceDirectory, context);
        }

        public DatabaseSeeder CreateSeeder() =>
            new(Context, new JsonSeedDataReader(_sourceDirectory));

        public void Dispose()
        {
            Context.Dispose();
            _connection.Dispose();
            Directory.Delete(_sourceDirectory, recursive: true);
        }

        private static void WriteSeedFiles(string directory, bool invalidOrders)
        {
            File.WriteAllText(Path.Combine(directory, "customers.json"), """
                [
                  {
                    "id": "8ee65b9a-6746-4401-a885-09a9f7c67ed4",
                    "name": "Jose Sainz",
                    "email": "jose.sainz@example.com",
                    "phonenumber": "123"
                  }
                ]
                """);
            File.WriteAllText(Path.Combine(directory, "products.json"), """
                [
                  {
                    "id": "b6e2e2c2-7e2a-4e2e-9b2a-1c2e2e2e2e2e",
                    "sku": "7798186031828",
                    "internalCode": "INT-001",
                    "name": "Product",
                    "description": "Seed product",
                    "currentUnitPrice": 10.5,
                    "stockQuantity": 50,
                    "isActive": true
                  }
                ]
                """);
            File.WriteAllText(
                Path.Combine(directory, "orders.json"),
                invalidOrders
                    ? "[ invalid json ]"
                    : """
                      [
                        {
                          "id": "c9d8e726-5a4b-3c2c-1e0f-9a8b7c6d5e2f",
                          "customerId": "8ee65b9a-6746-4401-a885-09a9f7c67ed4",
                          "shippingAddress": "Shipping",
                          "billingAddress": "Billing",
                          "date": "2024-06-01T10:00:00Z",
                          "totalAmount": 21,
                          "status": 0
                        }
                      ]
                      """);
            File.WriteAllText(Path.Combine(directory, "orderItems.json"), """
                [
                  {
                    "id": "c3333333-3333-3333-3333-333333333333",
                    "orderId": "c9d8e726-5a4b-3c2c-1e0f-9a8b7c6d5e2f",
                    "productId": "b6e2e2c2-7e2a-4e2e-9b2a-1c2e2e2e2e2e",
                    "quantity": 2,
                    "price": 21
                  }
                ]
                """);
        }
    }
}
