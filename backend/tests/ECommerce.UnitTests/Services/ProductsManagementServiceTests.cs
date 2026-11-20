using System.Linq.Expressions;
using Dsw2025Tpi.Application.Dtos;
using Dsw2025Tpi.Application.Exceptions;
using Dsw2025Tpi.Application.Services;
using Dsw2025Tpi.Domain.Entities;
using Dsw2025Tpi.Domain.Interfaces;
using Moq;

namespace ECommerce.UnitTests.Services;

public class ProductsManagementServiceTests
{
    [Fact]
    public async Task AddProduct_WithValidData_ReturnsProductAndCallsRepositoryAdd()
    {
        var repository = CreateRepository();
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
        Assert.Equal("Mouse Gamer", result.Name);
        Assert.Equal(49.99m, result.CurrentUnitPrice);
        Assert.Equal(10, result.StockQuantity);
        Assert.True(result.IsActive);
        repository.Verify(r => r.Add(It.Is<Product>(p =>
            p.Sku == result.Sku
            && p.InternalCode == result.InternalCode
            && p.Name == result.Name
            && p.CurrentUnitPrice == result.CurrentUnitPrice
            && p.StockQuantity == result.StockQuantity)), Times.Once);
    }

    [Fact]
    public async Task AddProduct_WithDuplicateSku_ThrowsDuplicatedEntityException()
    {
        var repository = CreateRepository();
        repository
            .Setup(r => r.First<Product>(It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<string[]>()))
            .ReturnsAsync((Expression<Func<Product, bool>> predicate, string[] _) =>
                new[] { MakeProduct("SKU-123", "INT-999", "Existing Product") }
                    .FirstOrDefault(predicate.Compile()));
        var service = new ProductsManagementService(repository.Object);

        var exception = await Assert.ThrowsAsync<DuplicatedEntityException>(
            () => service.AddProduct(ValidProductRequest()));

        Assert.Contains("SKU-123", exception.Message);
        repository.Verify(r => r.Add(It.IsAny<Product>()), Times.Never);
    }

    [Theory]
    [InlineData(0, 49.99, "Stock cannot be negative or zero.")]
    [InlineData(-1, 49.99, "Stock cannot be negative or zero.")]
    [InlineData(10, 0, "CurrentUnitPrice cannot be negative or zero.")]
    [InlineData(10, -1, "CurrentUnitPrice cannot be negative or zero.")]
    public async Task AddProduct_WithInvalidStockOrPrice_ThrowsValidationExceptionBeforeRepositoryAccess(
        int stockQuantity,
        decimal currentUnitPrice,
        string expectedError)
    {
        var repository = CreateRepository();
        var service = new ProductsManagementService(repository.Object);

        var exception = await Assert.ThrowsAsync<ValidationException>(() =>
            service.AddProduct(ValidProductRequest() with
            {
                StockQuantity = stockQuantity,
                CurrentUnitPrice = currentUnitPrice
            }));

        Assert.NotEmpty(exception.Errors);
        Assert.Contains(exception.Errors, error => error.Message == expectedError);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetProducts_WhenIncludeInactiveIsFalse_ReturnsOnlyActiveProducts()
    {
        var products = new[]
        {
            MakeProduct("SKU-001", "INT-001", "Active Mouse", isActive: true),
            MakeProduct("SKU-002", "INT-002", "Inactive Keyboard", isActive: false)
        };
        var repository = CreateRepository();
        SetupFilteredProducts(repository, products);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.GetAllProducts(new ProductModel.FilterProduct(
            "enabled", null, 1, 10));

        var product = Assert.Single(result.ProductItems);
        Assert.Equal("Active Mouse", product.Name);
        Assert.Equal(1, result.Total);
    }

    [Fact]
    public async Task GetProducts_WithPaginationFilter_AppliesSkipAndTakeCorrectly()
    {
        var products = Enumerable.Range(1, 15)
            .Select(i => MakeProduct($"SKU-{i:000}", $"INT-{i:000}", $"Product {i:00}"))
            .ToArray();
        var repository = CreateRepository();
        SetupFilteredProducts(repository, products);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.GetAllProducts(new ProductModel.FilterProduct(
            null, null, 2, 5));

        Assert.Equal(15, result.Total);
        Assert.Equal(5, result.ProductItems.Count);
        Assert.Equal(
            new[] { "SKU-006", "SKU-007", "SKU-008", "SKU-009", "SKU-010" },
            result.ProductItems.Select(p => p.Sku));
    }

    [Theory]
    [InlineData("mouse", "Mouse Gamer", "SKU-001", "INT-001")]
    [InlineData("sku-002", "Teclado Mecánico", "SKU-002", "INT-002")]
    [InlineData("int-003", "Monitor", "SKU-003", "INT-003")]
    public async Task GetProducts_WithSearchTerm_FiltersByNameSkuOrInternalCode(
        string search,
        string expectedName,
        string expectedSku,
        string expectedInternalCode)
    {
        var products = new[]
        {
            MakeProduct("SKU-001", "INT-001", "Mouse Gamer"),
            MakeProduct("SKU-002", "INT-002", "Teclado Mecánico"),
            MakeProduct("SKU-003", "INT-003", "Monitor")
        };
        var repository = CreateRepository();
        SetupFilteredProducts(repository, products);
        var service = new ProductsManagementService(repository.Object);

        var result = await service.GetAllProducts(new ProductModel.FilterProduct(
            null, search, 1, 10));

        var product = Assert.Single(result.ProductItems);
        Assert.Equal(expectedName, product.Name);
        Assert.Equal(expectedSku, product.Sku);
        Assert.Equal(expectedInternalCode, product.InternalCode);
    }

    private static Mock<IRepository> CreateRepository() => new();

    private static ProductModel.Request ValidProductRequest() =>
        new("SKU-123", "INT-123", "Mouse Gamer", "High precision gaming mouse", 49.99m, 10);

    private static Product MakeProduct(
        string sku,
        string internalCode,
        string name,
        bool isActive = true) =>
        new(sku, internalCode, name, "Product description", 25m, 10)
        {
            IsActive = isActive
        };

    private static void SetupFilteredProducts(Mock<IRepository> repository, Product[] products)
    {
        repository
            .Setup(r => r.GetFiltered<Product>(
                It.IsAny<Expression<Func<Product, bool>>>(), It.IsAny<string[]>()))
            .Returns((Expression<Func<Product, bool>> predicate, string[] _) =>
                Task.FromResult<IEnumerable<Product>?>(
                    products.Where(predicate.Compile()).ToList()));
    }
}
