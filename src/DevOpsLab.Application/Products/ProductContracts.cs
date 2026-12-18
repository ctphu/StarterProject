using DevOpsLab.Domain.Entities;

namespace DevOpsLab.Application.Products;

public sealed record CreateProductRequest(Guid CategoryId, string Sku, string Name, decimal Price, int StockQuantity, string Subtitle);

public sealed record ChangePriceRequest(decimal NewPrice);

public sealed record SetSalePriceRequest(decimal SalePrice);

public sealed record ReserveStockRequest(int Quantity);

// ListPrice and SalePrice are added at the END: the response only gets bigger,
// so the previous version's clients keep working (additive API change).
public sealed record ProductResponse(
    Guid Id,
    Guid CategoryId,
    string Sku,
    string Name,
    string Subtitle,
    decimal Price,
    int StockQuantity,
    bool IsActive,
    DateTime CreatedAtUtc,
    decimal? ListPrice,
    decimal? SalePrice)
{
    public static ProductResponse FromEntity(Product product) => new(
        product.Id,
        product.CategoryId,
        product.Sku,
        product.Name,
        product.Subtitle,
        product.Price,
        product.StockQuantity,
        product.IsActive,
        product.CreatedAtUtc,
        product.ListPrice ?? product.Price,
        product.SalePrice);
}