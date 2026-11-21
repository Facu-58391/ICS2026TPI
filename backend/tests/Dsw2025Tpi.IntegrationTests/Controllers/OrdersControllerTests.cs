using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Application.Exceptions;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Dsw2025Tpi.IntegrationTests.Controllers;

[Collection("IntegrationTests")]
public sealed class OrdersControllerTests : IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory = new();

    public Task InitializeAsync() => _factory.InitializeDatabasesAsync();

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task CreateOrder_WhenUnauthenticated_ReturnsUnauthorized()
    {
        var customer = new Customer("Cliente de prueba", "cliente@example.com", "1122334455");
        var product = NewProduct("SKU-201", "INT-201", stock: 10);
        await SeedOrderDependenciesAsync(customer, product);
        using var client = _factory.CreateApiClient();
        var request = ValidOrder(customer.Id, product.Id, quantity: 3);

        using var response = await client.PostAsJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CreateOrder_WhenAuthenticatedWithValidData_ReturnsCreatedAndPersistsOrderAndStockInSqlite()
    {
        using var client = _factory.CreateApiClient();
        var customerId = Assert.IsType<Guid>(await TestAuthentication.SignInAsync(_factory, client, "Client"));
        var product = NewProduct("SKU-201", "INT-201", stock: 10);
        await SeedProductAsync(product);
        var request = ValidOrder(customerId, product.Id, quantity: 3);

        using var response = await client.PostAsJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var created = await response.Content.ReadFromJsonAsync<OrderModel.Response>();
        Assert.NotNull(created);
        var location = new Uri(client.BaseAddress!, response.Headers.Location!);
        Assert.Equal($"/api/orders/{created.Id}", location.AbsolutePath);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        var persistedOrder = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == created.Id);
        var persistedItems = await db.OrderItems.AsNoTracking().Where(i => i.OrderId == created.Id).ToListAsync();
        var persistedItem = Assert.Single(persistedItems);
        var persistedProduct = await db.Products.AsNoTracking().SingleAsync(p => p.Id == product.Id);

        Assert.Equal(customerId, persistedOrder.CustomerId);
        Assert.Equal("Calle de prueba 100", persistedOrder.ShippingAddress);
        Assert.Equal("Calle de prueba 100", persistedOrder.BillingAddress);
        Assert.Equal(product.Id, persistedItem.ProductId);
        Assert.Equal(3, persistedItem.Quantity);
        Assert.Equal(25.50m, persistedItem.Price);
        Assert.Equal(76.50m, persistedOrder.TotalAmount);
        Assert.Equal(7, persistedProduct.StockQuantity);
    }

    [Fact]
    public async Task CreateOrder_WhenStockIsInsufficient_ReturnsBadRequestWithErrorMessage()
    {
        using var client = _factory.CreateApiClient();
        var customerId = Assert.IsType<Guid>(await TestAuthentication.SignInAsync(_factory, client, "Client"));
        var product = NewProduct("SKU-201", "INT-201", stock: 2);
        await SeedProductAsync(product);
        var request = ValidOrder(customerId, product.Id, quantity: 5);

        using var response = await client.PostAsJsonAsync("/api/orders", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using (var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            Assert.Contains("Insufficient stock", json.RootElement.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(ExceptionErrorCodes.InsufficientStock, json.RootElement.GetProperty("errors")[0].GetProperty("Code").GetInt32());
        }

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        Assert.Equal(2, await db.Products.AsNoTracking().Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync());
        Assert.Empty(await db.Orders.AsNoTracking().ToListAsync());
        Assert.Empty(await db.OrderItems.AsNoTracking().ToListAsync());
    }

    private async Task SeedOrderDependenciesAsync(Customer customer, Product product)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        db.Customers.Add(customer);
        db.Products.Add(product);
        await db.SaveChangesAsync();
    }

    private async Task SeedProductAsync(Product product)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        db.Products.Add(product);
        await db.SaveChangesAsync();
    }

    private static OrderModel.OrderRequest ValidOrder(Guid customerId, Guid productId, int quantity) =>
        new(customerId, "Calle de prueba 100", "Calle de prueba 100", null,
            [new OrderItemModel.OrderItemRequest(productId, quantity)]);

    private static Product NewProduct(string sku, string internalCode, int stock) =>
        new(sku, internalCode, "Mouse gamer", "Mouse USB de prueba", 25.50m, stock);
}
