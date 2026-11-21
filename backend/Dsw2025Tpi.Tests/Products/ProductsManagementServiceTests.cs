using System.Linq.Expressions;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Application.Exceptions;
using Dsw2025Tpi.Application.Services;
using Dsw2025Tpi.Domain.Entities;
using Dsw2025Tpi.Domain.Interfaces;
using Moq;

namespace Dsw2025Tpi.Tests.Products;

public class ProductsManagementServiceTests
{
    [Fact]
    public async Task AddProduct_WithValidData_ReturnsProductAndCallsRepositoryAdd()
    {
        var repository = new Mock<IRepository>();
        repository
            .Setup(r => r.First<Product>(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync((Product?)null);
        repository
            .Setup(r => r.Add(It.IsAny<Product>()))
            .ReturnsAsync((Product product) => product);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.AddProduct(ValidProductRequest());

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("SKU-123", result.Sku);
        Assert.Equal("INT-123", result.InternalCode);
        Assert.Equal("Wireless mouse", result.Name);
        Assert.Equal(25.50m, result.CurrentUnitPrice);
        Assert.Equal(10, result.StockQuantity);
        repository.Verify(r => r.Add(It.Is<Product>(p =>
            p.Sku == "SKU-123" && p.Name == "Wireless mouse")), Times.Once);
    }

    [Fact]
    public async Task AddProduct_WithDuplicateSku_ThrowsDuplicatedEntityException()
    {
        var repository = new Mock<IRepository>();
        repository
            .Setup(r => r.First<Product>(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync(NewProduct("SKU-123", "INT-456", "Existing mouse"));
        var service = new ProductsManagementService(repository.Object);

        var exception = await Assert.ThrowsAsync<DuplicatedEntityException>(
            () => service.AddProduct(ValidProductRequest()));

        Assert.Contains("SKU", exception.Message);
        repository.Verify(r => r.Add(It.IsAny<Product>()), Times.Never);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(10, 0)]
    public async Task AddProduct_WithInvalidStockOrPrice_ThrowsInvalidDataException(
        decimal price,
        int stock)
    {
        var repository = new Mock<IRepository>();
        var service = new ProductsManagementService(repository.Object);
        var request = ValidProductRequest() with
        {
            CurrentUnitPrice = price,
            StockQuantity = stock
        };

        await Assert.ThrowsAsync<ValidationException>(() => service.AddProduct(request));

        repository.Verify(
            r => r.First<Product>(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<string[]>()),
            Times.Never);
        repository.Verify(r => r.Add(It.IsAny<Product>()), Times.Never);
    }

    [Fact]
    public async Task GetProducts_WhenIncludeInactiveIsFalse_ReturnsOnlyActiveProducts()
    {
        var products = new[]
        {
            NewProduct("SKU-001", "INT-001", "Active mouse"),
            NewProduct("SKU-002", "INT-002", "Inactive keyboard", isActive: false)
        };
        var repository = RepositoryReturningFilteredProducts(products);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.GetAllProducts(new ProductModel.FilterProduct(
            "enabled", null, 1, 10));

        var product = Assert.Single(result.ProductItems);
        Assert.Equal("Active mouse", product.Name);
        Assert.Equal(1, result.Total);
    }

    [Fact]
    public async Task GetProducts_WithPaginationFilter_AppliesSkipAndTakeCorrectly()
    {
        var products = Enumerable.Range(1, 15)
            .Select(i => NewProduct($"SKU-{i:D3}", $"INT-{i:D3}", $"Product {i}"))
            .ToArray();
        var repository = RepositoryReturningFilteredProducts(products);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.GetAllProducts(new ProductModel.FilterProduct(
            null, null, 2, 5));

        Assert.Equal(15, result.Total);
        Assert.Equal(5, result.ProductItems.Count);
        Assert.Equal(
            new[] { "SKU-006", "SKU-007", "SKU-008", "SKU-009", "SKU-010" },
            result.ProductItems.Select(p => p.Sku));
    }

    [Fact]
    public async Task GetProducts_WithSearchTerm_FiltersByNameSkuOrInternalCode()
    {
        var products = new[]
        {
            NewProduct("SKU-001", "INT-001", "Gaming mouse"),
            NewProduct("SKU-002", "INT-002", "Gaming keyboard"),
            NewProduct("SKU-MOUSE", "INT-003", "Monitor"),
            NewProduct("SKU-004", "INT-MOUSE", "Headphones"),
            NewProduct("SKU-005", "INT-005", "Monitor stand")
        };
        var repository = RepositoryReturningFilteredProducts(products);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.GetAllProducts(new ProductModel.FilterProduct(
            null, "mouse", 1, 10));

        Assert.Equal(
            new[] { "Gaming mouse", "Headphones", "Monitor" },
            result.ProductItems.Select(p => p.Name).OrderBy(name => name));
        Assert.Equal(3, result.Total);
    }

    private static ProductModel.Request ValidProductRequest() =>
        new("SKU-123", "INT-123", "Wireless mouse", "A wireless mouse", 25.50m, 10);

    private static Product NewProduct(
        string sku,
        string internalCode,
        string name,
        bool isActive = true)
    {
        var product = new Product(sku, internalCode, name, $"{name} description", 25m, 10)
        {
            IsActive = isActive
        };
        return product;
    }

    private static Mock<IRepository> RepositoryReturningFilteredProducts(
        IEnumerable<Product> products)
    {
        var repository = new Mock<IRepository>();
        repository
            .Setup(r => r.GetFiltered<Product>(
                It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync((Expression<Func<Product, bool>> predicate, string[] _) =>
                products.Where(predicate.Compile()).ToList());
        return repository;
    }
}
