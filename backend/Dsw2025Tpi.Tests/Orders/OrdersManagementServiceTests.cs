using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Application.Exceptions;
using Dsw2025Tpi.Application.Services;
using Dsw2025Tpi.Domain.Entities;
using Dsw2025Tpi.Domain.Interfaces;
using Moq;
using InvalidOperationException = Dsw2025Tpi.Application.Exceptions.InvalidOperationException;

namespace Dsw2025Tpi.Tests.Orders;

public class OrdersManagementServiceTests
{
    [Fact]
    public async Task CreateOrder_WithValidItemsAndStock_CalculatesTotalAndDecrementsProductStock()
    {
        var repository = new Mock<IRepository>();
        var customer = new Customer("Test customer", "customer@example.com", "555-0100");
        var product = NewProduct(stock: 10, price: 12.50m);
        repository
            .Setup(r => r.GetById<Customer>(customer.Id, It.IsAny<string[]>()))
            .ReturnsAsync(customer);
        repository
            .Setup(r => r.GetById<Product>(product.Id, It.IsAny<string[]>()))
            .ReturnsAsync(product);
        repository
            .Setup(r => r.Update(It.IsAny<Product>()))
            .ReturnsAsync((Product updated) => updated);
        repository
            .Setup(r => r.Add(It.IsAny<Order>()))
            .ReturnsAsync((Order order) => order);
        var service = new OrdersManagementService(repository.Object);

        var result = await service.CreateOrderAsync(ValidOrderRequest(
            customer.Id, product.Id, quantity: 3));

        Assert.Equal(37.50m, result.TotalAmount);
        Assert.Equal(7, product.StockQuantity);
        Assert.Equal(37.50m, Assert.Single(result.OrderItems).Subtotal);
        repository.Verify(r => r.Update(It.Is<Product>(p =>
            p.Id == product.Id && p.StockQuantity == 7)), Times.Once);
        repository.Verify(r => r.Add(It.Is<Order>(order =>
            order.TotalAmount == 37.50m)), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_WhenProductStockIsInsufficient_ThrowsInsufficientStockException()
    {
        var repository = new Mock<IRepository>();
        var customer = new Customer("Test customer", "customer@example.com", "555-0100");
        var product = NewProduct(stock: 2, price: 12.50m);
        repository
            .Setup(r => r.GetById<Customer>(customer.Id, It.IsAny<string[]>()))
            .ReturnsAsync(customer);
        repository
            .Setup(r => r.GetById<Product>(product.Id, It.IsAny<string[]>()))
            .ReturnsAsync(product);
        var service = new OrdersManagementService(repository.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateOrderAsync(ValidOrderRequest(customer.Id, product.Id, quantity: 5)));

        Assert.Equal(2, product.StockQuantity);
        repository.Verify(r => r.Update(It.IsAny<Product>()), Times.Never);
        repository.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task CreateOrder_WhenCustomerDoesNotExist_ThrowsCustomerNotFoundException()
    {
        var repository = new Mock<IRepository>();
        repository
            .Setup(r => r.GetById<Customer>(It.IsAny<Guid>(), It.IsAny<string[]>()))
            .ReturnsAsync((Customer?)null);
        var service = new OrdersManagementService(repository.Object);
        var request = ValidOrderRequest(Guid.NewGuid(), Guid.NewGuid(), quantity: 1);

        var exception = await Assert.ThrowsAsync<PreconditionException>(
            () => service.CreateOrderAsync(request));

        Assert.Contains("Customer not found", exception.Message);
        repository.Verify(
            r => r.GetById<Product>(It.IsAny<Guid>(), It.IsAny<string[]>()),
            Times.Never);
        repository.Verify(r => r.Update(It.IsAny<Product>()), Times.Never);
        repository.Verify(r => r.Add(It.IsAny<Order>()), Times.Never);
    }

    private static OrderModel.OrderRequest ValidOrderRequest(
        Guid customerId,
        Guid productId,
        int quantity) =>
        new(customerId, "123 Main Street", "123 Main Street", null,
            new List<OrderItemModel.OrderItemRequest>
            {
                new(productId, quantity)
            });

    private static Product NewProduct(int stock, decimal price) =>
        new("SKU-123", "INT-123", "Wireless mouse", "A wireless mouse", price, stock);
}
