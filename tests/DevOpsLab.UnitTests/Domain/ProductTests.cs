using DevOpsLab.Domain.Common;
using DevOpsLab.Domain.Entities;
using Xunit;

namespace DevOpsLab.UnitTests.Domain;

/// <summary>
/// Every test follows the 3A structure: Arrange - Act - Assert.
/// Session 3 extends this class; do not delete the failure-case tests.
/// </summary>
public class ProductTests
{
    private static readonly Guid CategoryId = Guid.NewGuid();

    [Fact]
    public void Create_WithValidData_NormalisesSkuAndActivatesProduct()
    {
        // Arrange
        const string rawSku = " lap-14-pro ";

        // Act
        var product = Product.Create(CategoryId, rawSku, " 14-inch Pro Laptop ", 1899.004m, 25, " Workstation notebook ");

        // Assert
        Assert.Equal("LAP-14-PRO", product.Sku);
        Assert.Equal("14-inch Pro Laptop", product.Name);
        Assert.Equal("Workstation notebook", product.Subtitle);
        Assert.Equal(1899.00m, product.Price);
        Assert.Equal(25, product.StockQuantity);
        Assert.True(product.IsActive);
        Assert.NotEqual(Guid.Empty, product.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AB")]
    [InlineData("THIS-SKU-IS-DEFINITELY-FAR-TOO-LONG-FOR-THE-RULE")]
    [InlineData("BAD SKU")]
    [InlineData("BAD_SKU")]
    public void Create_WithInvalidSku_ThrowsBusinessRuleViolation(string sku)
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(
            () => Product.Create(CategoryId, sku, "Valid name", 10m, 1, "Valid subtitle"));

        Assert.StartsWith("product.sku", exception.Rule);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingOrBlankSubtitle_DefaultsToTrimmedName(string subtitle)
    {
        var product = Product.Create(CategoryId, "SKU-001", "  Valid name  ", 10m, 1, subtitle);

        Assert.Equal("Valid name", product.Name);
        Assert.Equal("Valid name", product.Subtitle);
    }

    [Fact]
    public void Create_WithTooLongSubtitle_ThrowsBusinessRuleViolation()
    {
        var tooLongSubtitle = new string('A', Product.SubtitleMaxLength + 1);

        var exception = Assert.Throws<BusinessRuleViolationException>(
            () => Product.Create(CategoryId, "SKU-001", "Valid name", 10m, 1, tooLongSubtitle));

        Assert.Equal("product.subtitle.tooLong", exception.Rule);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-100)]
    public void Create_WithNonPositivePrice_ThrowsBusinessRuleViolation(decimal price)
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(
            () => Product.Create(CategoryId, "SKU-001", "Valid name", price, 1, "Valid subtitle"));

        Assert.Equal("product.price.positive", exception.Rule);
    }

    [Fact]
    public void Create_WithEmptyCategory_ThrowsBusinessRuleViolation()
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(
            () => Product.Create(Guid.Empty, "SKU-001", "Valid name", 10m, 1, "Valid subtitle"));

        Assert.Equal("product.category.required", exception.Rule);
    }

    [Fact]
    public void Create_WithNegativeStock_ThrowsBusinessRuleViolation()
    {
        var exception = Assert.Throws<BusinessRuleViolationException>(
            () => Product.Create(CategoryId, "SKU-001", "Valid name", 10m, -1, "Valid subtitle"));

        Assert.Equal("product.stock.negative", exception.Rule);
    }

    [Fact]
    public void ChangePrice_WithinAllowedIncrease_UpdatesPrice()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        product.ChangePrice(150m);

        Assert.Equal(150m, product.Price);
    }

    [Fact]
    public void ChangePrice_AboveMaximumIncrease_ThrowsBusinessRuleViolation()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.ChangePrice(150.01m));

        Assert.Equal("product.price.increaseTooLarge", exception.Rule);
        Assert.Equal(100m, product.Price);
    }

    [Fact]
    public void Reserve_WithSufficientStock_DecreasesStock()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        product.Reserve(4);

        Assert.Equal(6, product.StockQuantity);
    }

    [Fact]
    public void Reserve_MoreThanAvailable_ThrowsAndLeavesStockUnchanged()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.Reserve(11));

        Assert.Equal("product.reserve.insufficientStock", exception.Rule);
        Assert.Equal(10, product.StockQuantity);
    }

    [Fact]
    public void Reserve_OnInactiveProduct_ThrowsBusinessRuleViolation()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");
        product.Deactivate();

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.Reserve(1));

        Assert.Equal("product.inactive", exception.Rule);
    }

    [Fact]
    public void Restock_WithPositiveQuantity_IncreasesStock()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        product.Restock(5);

        Assert.Equal(15, product.StockQuantity);
    }

    // ---- Pricing: list price, sale price, effective price (Session 10, Migrate) ----

    // A row written by the Expand version: Price is filled, ListPrice is NULL.
    private static Product LegacyRow(decimal price)
    {
        var product = Product.Create(CategoryId, "OLD-001", "Old row", price, 1, "Old row");
        typeof(Product).GetProperty(nameof(Product.ListPrice))!.SetValue(product, null);
        return product;
    }

    [Fact]
    public void Create_SetsListPriceToPrice_WithoutSale()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        Assert.Equal(100m, product.ListPrice);
        Assert.Null(product.SalePrice);
        Assert.Equal(100m, product.Price);
    }

    [Fact]
    public void ChangePrice_WithoutSale_UpdatesListPriceAndPrice()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        product.ChangePrice(120m);

        Assert.Equal(120m, product.ListPrice);
        Assert.Equal(120m, product.Price);
        Assert.Null(product.SalePrice);
    }

    [Fact]
    public void ChangePrice_WhileOnSale_ChangesListPriceAndKeepsPriceAtSalePrice()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");
        product.SetSalePrice(80m);

        product.ChangePrice(120m);

        Assert.Equal(120m, product.ListPrice);
        Assert.Equal(80m, product.SalePrice);
        Assert.Equal(80m, product.Price);
    }

    [Fact]
    public void ChangePrice_IncreaseIsMeasuredAgainstListPrice_NotSalePrice()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");
        product.SetSalePrice(50m);

        // 150 is exactly +50% of the LIST price (100); it would be +200% of the sale price (50).
        product.ChangePrice(150m);

        Assert.Equal(150m, product.ListPrice);
        Assert.Equal(50m, product.Price);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(80)]
    public void ChangePrice_AtOrBelowSalePrice_ThrowsBelowSale(decimal newListPrice)
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");
        product.SetSalePrice(90m);

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.ChangePrice(newListPrice));

        Assert.Equal("product.price.belowSale", exception.Rule);
        Assert.Equal(100m, product.ListPrice);
        Assert.Equal(90m, product.Price);
    }

    [Fact]
    public void SetSalePrice_BelowListPrice_SetsSaleAndEffectivePrice()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        product.SetSalePrice(79.994m);

        Assert.Equal(100m, product.ListPrice);
        Assert.Equal(79.99m, product.SalePrice);
        Assert.Equal(79.99m, product.Price);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void SetSalePrice_NotPositive_ThrowsSalePositive(decimal salePrice)
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.SetSalePrice(salePrice));

        Assert.Equal("product.sale.positive", exception.Rule);
        Assert.Null(product.SalePrice);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(100.01)]
    [InlineData(150)]
    public void SetSalePrice_AtOrAboveListPrice_ThrowsNotBelowList(decimal salePrice)
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.SetSalePrice(salePrice));

        Assert.Equal("product.sale.notBelowList", exception.Rule);
        Assert.Null(product.SalePrice);
        Assert.Equal(100m, product.Price);
    }

    [Fact]
    public void ClearSalePrice_RestoresListPrice()
    {
        var product = Product.Create(CategoryId, "SKU-001", "Valid name", 100m, 10, "Valid subtitle");
        product.SetSalePrice(80m);

        product.ClearSalePrice();

        Assert.Null(product.SalePrice);
        Assert.Equal(100m, product.ListPrice);
        Assert.Equal(100m, product.Price);
    }

    // ---- Rows written by the previous (Expand) version: ListPrice is NULL ----

    [Fact]
    public void LegacyRow_SetSalePrice_FillsListPriceFromPrice()
    {
        var product = LegacyRow(100m);
        Assert.Null(product.ListPrice);

        product.SetSalePrice(80m);

        Assert.Equal(100m, product.ListPrice);
        Assert.Equal(80m, product.SalePrice);
        Assert.Equal(80m, product.Price);
    }

    [Fact]
    public void LegacyRow_ChangePrice_UsesPriceAsListPriceAndFillsIt()
    {
        var product = LegacyRow(100m);

        product.ChangePrice(120m);

        Assert.Equal(120m, product.ListPrice);
        Assert.Equal(120m, product.Price);
    }

    [Fact]
    public void LegacyRow_ChangePrice_AboveMaximumIncrease_Throws()
    {
        var product = LegacyRow(100m);

        var exception = Assert.Throws<BusinessRuleViolationException>(() => product.ChangePrice(150.01m));

        Assert.Equal("product.price.increaseTooLarge", exception.Rule);
    }

    [Fact]
    public void LegacyRow_ClearSalePrice_FillsListPriceFromPrice()
    {
        var product = LegacyRow(100m);

        product.ClearSalePrice();

        Assert.Equal(100m, product.ListPrice);
        Assert.Null(product.SalePrice);
        Assert.Equal(100m, product.Price);
    }
}