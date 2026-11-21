using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Domain.Entities;

namespace Dsw2025Tpi.EndToEndTests;

public sealed class OrderFlowTests
{
    [Fact]
    public async Task CreateOrder_WhenAuthenticatedAsClient_PersistsOrderAndUpdatesStock()
    {
        const string sku = "E2E-ORDER-001";
        const string username = "cliente-e2e";
        const string deliveryAddress = "Calle de prueba 100";
        const int initialStock = 10;
        const int quantity = 3;
        const decimal unitPrice = 25.50m;
        var password = $"E2e!{Guid.NewGuid():N}";
        var product = new Product(sku, "E2E-001", "Mouse de prueba", "Mouse USB", unitPrice, initialStock);

        await using var application = new EndToEndApplication();
        using var client = await application.StartAsync(product);

        var registration = new RegisterModel.RequestRegister(username, password, "cliente-e2e@example.test", "Client");
        using var registrationResponse = await client.PostAsJsonAsync("/api/auth/register", registration);
        Assert.Equal(HttpStatusCode.OK, registrationResponse.StatusCode);

        var credentials = new LoginModel.RequestLogin(username, password);
        using var loginResponse = await client.PostAsJsonAsync("/api/auth/login", credentials);
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var login = await loginResponse.Content.ReadFromJsonAsync<LoginModel.ResponseLogin>();
        Assert.NotNull(login);
        Assert.Equal("Client", login.User.Role);
        Assert.False(string.IsNullOrWhiteSpace(login.Token));
        var customerId = Assert.IsType<Guid>(login.User.CustomerId);
        Assert.NotEqual(Guid.Empty, customerId);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);

        var productBeforeOrder = await GetProductAsync(client, sku);
        Assert.Equal(initialStock, productBeforeOrder.StockQuantity);
        Assert.Equal(unitPrice, productBeforeOrder.CurrentUnitPrice);

        var orderRequest = new OrderModel.OrderRequest(customerId, deliveryAddress, deliveryAddress, null,
            [new OrderItemModel.OrderItemRequest(productBeforeOrder.Id, quantity)]);
        using var createResponse = await client.PostAsJsonAsync("/api/orders", orderRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var createdOrder = await createResponse.Content.ReadFromJsonAsync<OrderModel.Response>();
        Assert.NotNull(createdOrder);
        Assert.NotEqual(Guid.Empty, createdOrder.Id);
        Assert.NotNull(createResponse.Headers.Location);
        var orderUri = new Uri(client.BaseAddress!, $"/api/orders/{createdOrder.Id}");
        Assert.Equal(orderUri, new Uri(client.BaseAddress!, createResponse.Headers.Location));

        using var orderResponse = await client.GetAsync(orderUri);
        Assert.Equal(HttpStatusCode.OK, orderResponse.StatusCode);
        var confirmedOrder = await orderResponse.Content.ReadFromJsonAsync<OrderModel.Response>();
        Assert.NotNull(confirmedOrder);
        Assert.Equal(createdOrder.Id, confirmedOrder.Id);
        Assert.Equal(customerId, confirmedOrder.CustomerId);
        Assert.Equal(deliveryAddress, confirmedOrder.ShippingAddress);
        Assert.Equal(deliveryAddress, confirmedOrder.BillingAddress);
        Assert.Equal("PENDING", confirmedOrder.Status);

        var item = Assert.Single(confirmedOrder.OrderItems);
        Assert.Equal(productBeforeOrder.Id, item.ProductId);
        Assert.Equal(quantity, item.Quantity);
        Assert.Equal(unitPrice, item.Price);
        Assert.Equal(unitPrice * quantity, item.Subtotal);
        Assert.Equal(item.Subtotal, confirmedOrder.TotalAmount);

        var productAfterOrder = await GetProductAsync(client, sku);
        Assert.Equal(productBeforeOrder.Id, productAfterOrder.Id);
        Assert.Equal(initialStock - quantity, productAfterOrder.StockQuantity);
    }

    private static async Task<ProductModel.Response> GetProductAsync(HttpClient client, string sku)
    {
        using var response = await client.GetAsync($"/api/products?search={Uri.EscapeDataString(sku)}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<ProductModel.ResponsePagination>();
        Assert.NotNull(page);
        return Assert.Single(page.ProductItems, product => product.Sku == sku);
    }
}
