using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Application.Exceptions;
using Dsw2025Tpi.Application.Services;
using Dsw2025Tpi.Domain.Entities;
using Dsw2025Tpi.Domain.Interfaces;
using Moq;
using ApplicationInvalidOperationException = Dsw2025Tpi.Application.Exceptions.InvalidOperationException;

namespace ECommerce.UnitTests.Services;

public class OrdersManagementServiceTests
{

    [Fact]
    public async Task CreateOrder_WithValidItemsAndStock_CalculatesTotalAndDecrementsProductStock()
    {
        var customer = new Customer("Test Customer", "customer@example.com", "555-0100");
        var mouse = MakeProduct("SKU-001", "INT-001", "Mouse", 10m, 10);
        var keyboard = MakeProduct("SKU-002", "INT-002", "Keyboard", 25m, 8);
        var products = new[] { mouse, keyboard };
        var repository = CreateRepository(customer, products);
        var service = new OrdersManagementService(repository.Object);
        var request = new OrderModel.OrderRequest(
            customer.Id,
            "Shipping Address",
            "Billing Address",
            null,
            new List<OrderItemModel.OrderItemRequest>
            {
                new(mouse.Id, 2),
                new(keyboard.Id, 3)
            });

        var result = await service.CreateOrderAsync(request);

        Assert.Equal(95m, result.TotalAmount);
        Assert.Equal(new[] { 8, 5 }, products.Select(p => p.StockQuantity));
        Assert.Equal(new[] { 20m, 75m }, result.OrderItems.Select(i => i.Subtotal));
        repository.Verify(r => r.Update(mouse), Times.Once);
        repository.Verify(r => r.Update(keyboard), Times.Once);
        repository.Verify(r => r.Add(It.Is<Order>(order =>
            order.TotalAmount == 95m
            && order.OrderItems.Count == 2)), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_WhenProductStockIsInsufficient_ThrowsAndDoesNotMutateOrPersist()
    {
        var customer = new Customer("Test Customer", "customer@example.com", "555-0100");
        var product = MakeProduct("SKU-001", "INT-001", "Mouse", 10m, 2);
        var repository = CreateRepository(customer, new[] { product });
        var service = new OrdersManagementService(repository.Object);
        var request = CreateOrderRequest(customer.Id, product.Id, 5);

        var exception = await Assert.ThrowsAsync<ApplicationInvalidOperationException>(
            () => service.CreateOrderAsync(request));

        Assert.Contains("Insufficient stock", exception.Message);
        Assert.Equal(2, product.StockQuantity);
        repository.Verify(r => r.Update(It.IsAny<Product>()), Times.Never);
        repository.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrder_WhenCustomerDoesNotExist_ThrowsCustomerNotFoundWithoutProductOrOrderChanges()
    {
        var repository = new Mock<IRepository>();
        repository
            .Setup(r => r.GetById<Customer>(It.IsAny<Guid>(), It.IsAny<string[]>()))
            .ReturnsAsync((Customer?)null);
        var service = new OrdersManagementService(repository.Object);
        var request = CreateOrderRequest(Guid.NewGuid(), Guid.NewGuid(), 1);

        var exception = await Assert.ThrowsAsync<PreconditionException>(
            () => service.CreateOrderAsync(request));

        Assert.Contains("Customer not found", exception.Message);
        repository.Verify(
            r => r.GetById<Product>(It.IsAny<Guid>(), It.IsAny<string[]>()),
            Times.Never);
        repository.Verify(r => r.Update(It.IsAny<Product>()), Times.Never);
        repository.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
    }

    private static Mock<IRepository> CreateRepository(Customer customer, Product[] products)
    {
        var repository = new Mock<IRepository>();
        repository
            .Setup(r => r.GetById<Customer>(customer.Id, It.IsAny<string[]>()))
            .ReturnsAsync(customer);
        repository
            .Setup(r => r.GetById<Product>(It.IsAny<Guid>(), It.IsAny<string[]>()))
            .ReturnsAsync((Guid id, string[] _) => products.SingleOrDefault(p => p.Id == id));
        repository
            .Setup(r => r.Update(It.IsAny<Product>()))
            .ReturnsAsync((Product product) => product);
        repository
            .Setup(r => r.Add(It.IsAny<Order>()))
            .ReturnsAsync((Order order) => order);
        return repository;
    }

    private static Product MakeProduct(
        string sku,
        string internalCode,
        string name,
        decimal price,
        int stock) =>
        new(sku, internalCode, name, "Product description", price, stock);

    private static OrderModel.OrderRequest CreateOrderRequest(
        Guid customerId,
        Guid productId,
        int quantity) =>
        new(
            customerId,
            "Shipping Address",
            "Billing Address",
            null,
            new List<OrderItemModel.OrderItemRequest> { new(productId, quantity) });
}
