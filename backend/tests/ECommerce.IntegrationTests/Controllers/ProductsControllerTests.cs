using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Application.Exceptions;
using Dsw2025Tpi.Data;
using Dsw2025Tpi.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.IntegrationTests.Controllers;

[Collection("IntegrationTests")]
public sealed class ProductsControllerTests : IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory = new();

    public Task InitializeAsync() => _factory.InitializeDatabasesAsync();

    public Task DisposeAsync()
    {
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Post_Without_Credentials_Returns_Unauthorized()
    {
        using var client = _factory.CreateApiClient();
        var request = ValidProduct("SKU-101", "INT-101");

        using var response = await client.PostAsJsonAsync("/api/products", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_Post_Persists_Valid_Product()
    {
        using var client = _factory.CreateApiClient();
        await TestAuthentication.SignInAsync(_factory, client, "Admin");
        var request = ValidProduct("SKU-101", "INT-101");

        using var response = await client.PostAsJsonAsync("/api/products", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ProductModel.Response>();
        Assert.NotNull(created);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        var persisted = await db.Products.AsNoTracking().SingleAsync(p => p.Id == created.Id);

        Assert.Equal(request.Sku, persisted.Sku);
        Assert.Equal(request.InternalCode, persisted.InternalCode);
        Assert.Equal(request.Name, persisted.Name);
        Assert.Equal(request.Description, persisted.Description);
        Assert.Equal(request.CurrentUnitPrice, persisted.CurrentUnitPrice);
        Assert.Equal(request.StockQuantity, persisted.StockQuantity);
        Assert.True(persisted.IsActive);
    }

    [Fact]
    public async Task Admin_Post_Duplicate_Sku_Returns_Error_And_Preserves_Existing_Product()
    {
        var existing = Product("SKU-101", "INT-102");
        await SeedProductsAsync(existing);
        using var client = _factory.CreateApiClient();
        await TestAuthentication.SignInAsync(_factory, client, "Admin");
        var request = ValidProduct(existing.Sku, "INT-101");

        using var response = await client.PostAsJsonAsync("/api/products", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains("SKU", json.RootElement.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(ExceptionErrorCodes.DuplicateUSKU, json.RootElement.GetProperty("errors")[0].GetProperty("Code").GetInt32());

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        var skuRows = await db.Products.AsNoTracking().Where(p => p.Sku == existing.Sku).ToListAsync();
        var onlyProduct = Assert.Single(skuRows);
        Assert.Equal(existing.Id, onlyProduct.Id);
    }

    [Fact]
    public async Task Public_Get_Paginates_Active_Products_And_Exposes_Pagination_Totals()
    {
        var first = Product("SKU-101", "INT-101");
        var second = Product("SKU-102", "INT-102");
        var inactive = Product("SKU-100", "INT-100", active: false);
        await SeedProductsAsync(first, second, inactive);
        using var client = _factory.CreateApiClient();

        using var response = await client.GetAsync("/api/products?pageNumber=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        var items = json.RootElement.GetProperty("productItems");
        var onlyItem = Assert.Single(items.EnumerateArray());
        Assert.Equal(second.Id, onlyItem.GetProperty("id").GetGuid());
        Assert.Equal(2, json.RootElement.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, json.RootElement.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Public_Get_Search_Is_Case_Insensitive_And_Matches_Only_Active_Mouse()
    {
        var mouse = Product("SKU-101", "INT-101", name: "Mouse gamer");
        var keyboard = Product("SKU-102", "INT-102", name: "Teclado");
        var oldMouse = Product("SKU-103", "INT-103", name: "Mouse antiguo", active: false);
        await SeedProductsAsync(mouse, keyboard, oldMouse);
        using var client = _factory.CreateApiClient();

        using var response = await client.GetAsync("/api/products?search=mOuSe&pageNumber=1&pageSize=10&status=disabled");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = json.RootElement.GetProperty("productItems");
        var item = Assert.Single(items.EnumerateArray());
        Assert.Equal(mouse.Id, item.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Admin_Get_Without_Filter_Includes_Inactive_Product()
    {
        var inactive = Product("SKU-101", "INT-101", active: false);
        await SeedProductsAsync(inactive);
        using var client = _factory.CreateApiClient();
        await TestAuthentication.SignInAsync(_factory, client, "Admin");

        using var response = await client.GetAsync("/api/products/admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = json.RootElement.GetProperty("productItems");
        var inactiveItem = Assert.Single(items.EnumerateArray());
        Assert.Equal(inactive.Id, inactiveItem.GetProperty("id").GetGuid());
        Assert.False(inactiveItem.GetProperty("isActive").GetBoolean());
    }

    private async Task SeedProductsAsync(params Product[] products)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Dsw2025TpiContext>();
        db.Products.AddRange(products);
        await db.SaveChangesAsync();
    }

    private static ProductModel.Request ValidProduct(string sku, string internalCode) =>
        new(sku, internalCode, "Mouse gamer", "Mouse USB de prueba", 25.50m, 10);

    private static Product Product(string sku, string internalCode, string name = "Mouse gamer", bool active = true)
    {
        var product = new Product(sku, internalCode, name, "Mouse USB de prueba", 25.50m, 10)
        {
            IsActive = active
        };
        return product;
    }

}
