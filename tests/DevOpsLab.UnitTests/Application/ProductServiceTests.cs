using DevOpsLab.Application.Common;
using DevOpsLab.Application.Products;
using DevOpsLab.Domain.Common;
using DevOpsLab.Domain.Entities;
using DevOpsLab.UnitTests.Fakes;
using Xunit;

namespace DevOpsLab.UnitTests.Application;

public class ProductServiceTests
{
    private readonly FakeProductRepository _products = new();
    private readonly FakeCategoryRepository _categories = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly Guid _categoryId = Guid.NewGuid();

    private ProductService CreateSut()
    {
        _categories.Seed(_categoryId);
        return new ProductService(_products, _categories, _unitOfWork);
    }

    [Fact]
    public async Task CreateAsync_WithValidRequest_PersistsProduct()
    {
        var sut = CreateSut();
        var request = new CreateProductRequest(_categoryId, "sku-001", "Test product", 99.99m, 5, "Test subtitle");

        var response = await sut.CreateAsync(request);

        Assert.Equal("SKU-001", response.Sku);
        Assert.Equal("Test subtitle", response.Subtitle);
        Assert.Single(_products.Items);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_WithBlankSubtitle_ThrowsBusinessRuleViolation()
    {
        var sut = CreateSut();
        var request = new CreateProductRequest(_categoryId, "SKU-SUB-01", "Test product", 10m, 1, "   ");

        var exception = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => sut.CreateAsync(request));

        Assert.Equal("product.subtitle.required", exception.Rule);
        Assert.Empty(_products.Items);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateAsync_WithUnknownCategory_ThrowsNotFound()
    {
        var sut = CreateSut();
        var request = new CreateProductRequest(Guid.NewGuid(), "SKU-002", "Test product", 10m, 1, "Test subtitle");

        await Assert.ThrowsAsync<NotFoundException>(() => sut.CreateAsync(request));
        Assert.Empty(_products.Items);
    }

    [Fact]
    public async Task CreateAsync_WithDuplicateSku_ThrowsBusinessRuleViolation()
    {
        var sut = CreateSut();
        _products.Seed(Product.Create(_categoryId, "SKU-003", "Existing", 10m, 1, "Existing subtitle"));

        var request = new CreateProductRequest(_categoryId, "sku-003", "Duplicate", 10m, 1, "Duplicate subtitle");

        var exception = await Assert.ThrowsAsync<BusinessRuleViolationException>(() => sut.CreateAsync(request));

        Assert.Equal("product.sku.duplicate", exception.Rule);
        Assert.Single(_products.Items);
    }

    [Fact]
    public async Task GetAsync_WithUnknownId_ThrowsNotFound()
    {
        var sut = CreateSut();

        await Assert.ThrowsAsync<NotFoundException>(() => sut.GetAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListAsync_ClampsPageSizeToMaximum()
    {
        var sut = CreateSut();
        for (var i = 1; i <= 5; i++)
            _products.Seed(Product.Create(_categoryId, $"SKU-{i:000}", $"Product {i}", 10m, 1, $"Subtitle {i}"));

        var result = await sut.ListAsync(search: null, page: 1, pageSize: 5_000);

        Assert.Equal(ProductService.MaxPageSize, result.PageSize);
        Assert.Equal(5, result.TotalCount);
    }

    [Fact]
    public async Task ListAsync_WithSearchTerm_FiltersResults()
    {
        var sut = CreateSut();
        _products.Seed(
            Product.Create(_categoryId, "LAP-001", "Laptop", 10m, 1, "Portable laptop"),
            Product.Create(_categoryId, "MON-001", "Monitor", 10m, 1, "Desktop monitor"));

        var result = await sut.ListAsync(search: "lap", page: 1, pageSize: 20);

        Assert.Single(result.Items);
        Assert.Equal("LAP-001", result.Items[0].Sku);
    }

    [Fact]
    public async Task ReserveStockAsync_BeyondAvailableStock_ThrowsAndDoesNotSave()
    {
        var sut = CreateSut();
        var product = Product.Create(_categoryId, "SKU-004", "Test", 10m, 2, "Test subtitle");
        _products.Seed(product);

        await Assert.ThrowsAsync<BusinessRuleViolationException>(
            () => sut.ReserveStockAsync(product.Id, new ReserveStockRequest(3)));

        Assert.Equal(2, product.StockQuantity);
        Assert.Equal(0, _unitOfWork.SaveCount);
    }

    [Fact]
    public async Task ChangePriceAsync_WithValidPrice_SavesChange()
    {
        var sut = CreateSut();
        var product = Product.Create(_categoryId, "SKU-005", "Test", 100m, 2, "Test subtitle");
        _products.Seed(product);

        var response = await sut.ChangePriceAsync(product.Id, new ChangePriceRequest(120m));

        Assert.Equal(120m, response.Price);
        Assert.Equal(1, _unitOfWork.SaveCount);
    }
}