using System.Net;
using System.Net.Http.Json;
using DevOpsLab.Application.Common;
using DevOpsLab.Application.Products;
using DevOpsLab.IntegrationTests.Infrastructure;
using Xunit;

namespace DevOpsLab.IntegrationTests.Api;

public class ProductEndpointTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ProductEndpointTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task ListProducts_ReturnsSeededCatalog()
    {
        var client = _factory.CreateClient();

        var result = await client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/products");

        Assert.NotNull(result);
        Assert.True(result!.TotalCount >= 5);
    }

    [Fact]
    public async Task GetProduct_WithUnknownId_ReturnsNotFound()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync($"/api/products/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CreateProduct_WithInvalidPrice_ReturnsBadRequestWithRule()
    {
        var client = _factory.CreateClient();
        var list = await client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/products");
        var categoryId = list!.Items[0].CategoryId;

        var response = await client.PostAsJsonAsync("/api/products",
            new CreateProductRequest(categoryId, "NEG-001", "Invalid price", -5m, 1, "Test subtitle"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.NotNull(problem);
        Assert.True(problem!.ContainsKey("rule"));
    }

    [Fact]
    public async Task ReserveStock_BeyondAvailability_ReturnsBadRequest()
    {
        var client = _factory.CreateClient();
        var list = await client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/products");
        var product = list!.Items[0];

        var response = await client.PostAsJsonAsync(
            $"/api/products/{product.Id}/reserve",
            new ReserveStockRequest(product.StockQuantity + 1_000));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---- Pricing: list price, sale price, effective price (Session 10, Migrate) ----

    private static async Task<ProductResponse> CreateProductAsync(HttpClient client, string sku, decimal price)
    {
        var list = await client.GetFromJsonAsync<PagedResult<ProductResponse>>("/api/products");
        var categoryId = list!.Items[0].CategoryId;

        var response = await client.PostAsJsonAsync("/api/products",
            new CreateProductRequest(categoryId, sku, "Pricing test product", price, 5, "Pricing test"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ProductResponse>())!;
    }

    [Fact]
    public async Task CreateProduct_ReturnsListPriceEqualToPriceAndNoSale()
    {
        var client = _factory.CreateClient();

        var created = await CreateProductAsync(client, "PRC-001", 100m);

        Assert.Equal(100m, created.Price);
        Assert.Equal(100m, created.ListPrice);
        Assert.Null(created.SalePrice);
    }

    [Fact]
    public async Task SetSalePrice_ReturnsListSaleAndEffectivePrice()
    {
        var client = _factory.CreateClient();
        var product = await CreateProductAsync(client, "PRC-002", 100m);

        var response = await client.PutAsJsonAsync($"/api/products/{product.Id}/sale", new SetSalePriceRequest(80m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.Equal(80m, updated!.Price);
        Assert.Equal(100m, updated.ListPrice);
        Assert.Equal(80m, updated.SalePrice);
    }

    [Fact]
    public async Task SetSalePrice_NotBelowListPrice_ReturnsBadRequestWithRule()
    {
        var client = _factory.CreateClient();
        var product = await CreateProductAsync(client, "PRC-003", 100m);

        var response = await client.PutAsJsonAsync($"/api/products/{product.Id}/sale", new SetSalePriceRequest(100m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("product.sale.notBelowList", problem!["rule"].ToString());
    }

    [Fact]
    public async Task SetSalePrice_ForUnknownProduct_ReturnsNotFound()
    {
        var client = _factory.CreateClient();

        var response = await client.PutAsJsonAsync($"/api/products/{Guid.NewGuid()}/sale", new SetSalePriceRequest(10m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ClearSalePrice_RestoresListPrice()
    {
        var client = _factory.CreateClient();
        var product = await CreateProductAsync(client, "PRC-004", 100m);
        await client.PutAsJsonAsync($"/api/products/{product.Id}/sale", new SetSalePriceRequest(80m));

        var response = await client.DeleteAsync($"/api/products/{product.Id}/sale");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.Equal(100m, updated!.Price);
        Assert.Equal(100m, updated.ListPrice);
        Assert.Null(updated.SalePrice);
    }

    [Fact]
    public async Task ChangePrice_WhileOnSale_ChangesListPriceAndKeepsSalePrice()
    {
        var client = _factory.CreateClient();
        var product = await CreateProductAsync(client, "PRC-005", 100m);
        await client.PutAsJsonAsync($"/api/products/{product.Id}/sale", new SetSalePriceRequest(80m));

        var response = await client.PostAsJsonAsync($"/api/products/{product.Id}/price", new ChangePriceRequest(120m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.Equal(120m, updated!.ListPrice);
        Assert.Equal(80m, updated.SalePrice);
        Assert.Equal(80m, updated.Price);
    }
}