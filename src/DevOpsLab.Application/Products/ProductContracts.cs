using DevOpsLab.Domain.Entities;

namespace DevOpsLab.Application.Products;

public sealed record CreateProductRequest(Guid CategoryId, string Sku, string Name, decimal Price, int StockQuantity, string? Subtitle = null);

public sealed record ChangePriceRequest(decimal NewPrice);

public sealed record ReserveStockRequest(int Quantity);

public sealed record ProductResponse(
    Guid Id,
    Guid CategoryId,
    string Sku,
    string Name,
    string Subtitle,
    decimal Price,
    int StockQuantity,
    bool IsActive,
    DateTime CreatedAtUtc)
{
    public static ProductResponse FromEntity(Product product) => new(
        product.Id,
        product.CategoryId,
        product.Sku,
        product.Name,
        string.IsNullOrWhiteSpace(product.Subtitle) ? product.Name : product.Subtitle,
        product.Price,
        product.StockQuantity,
        product.IsActive,
        product.CreatedAtUtc);
}
