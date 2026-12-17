using NhatTanCard.Models;

namespace NhatTanCard.Services;

public static class ProductCodes
{
    public static string Default(int carrierId, int face)
    {
        var prefix = carrierId switch { 1 => "VT", 2 => "VN", 3 => "MB", 4 => "VNM", _ => $"N{carrierId}-" };
        return face % 1000 == 0 ? $"{prefix}{face / 1000}" : $"{prefix}{face}D";
    }

    public static string Label(Product product) => $"{product.Code ?? Default(product.CarrierId, product.Face)} · " +
        (product.Name ?? $"{product.Carrier.Name} · {DocumentExport.N(product.Face)} ₫");
}
