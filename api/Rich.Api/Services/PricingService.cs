using Microsoft.EntityFrameworkCore;
using Rich.Api.Data;
using Rich.Api.Domain;

namespace Rich.Api.Services;

public record CartLine(int VariantId, int Quantity);

public record QuoteLine(
    int VariantId, int ProductId, string Slug, string Name, string Color, string Size, string Image,
    decimal UnitPrice, decimal? CompareAtPrice, int Quantity, int Available, decimal LineTotal);

public record Quote(
    List<QuoteLine> Lines, List<int> MissingVariantIds, decimal Subtotal, decimal Discount, decimal Shipping,
    decimal Total, string? CouponCode, string? CouponError, decimal FreeShippingThreshold)
{
    public bool HasStockProblem => MissingVariantIds.Count > 0 || Lines.Any(x => x.Quantity > x.Available);
}

/// <summary>Sepet tutarının tek hesaplandığı yer. İstemciden asla fiyat kabul edilmez.</summary>
public class PricingService(RichDbContext db)
{
    public const decimal FreeShippingThreshold = 1500m;
    public const decimal ShippingFee = 79.90m;

    public async Task<Quote> QuoteAsync(IEnumerable<CartLine> cart, string? couponCode, CancellationToken ct)
    {
        var wanted = cart.GroupBy(x => x.VariantId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
        var ids = wanted.Keys.ToList();
        var variants = await db.Variants.AsNoTracking().Include(x => x.Product)
            .Where(x => ids.Contains(x.Id) && x.Product.IsActive).ToDictionaryAsync(x => x.Id, ct);

        var lines = ids.Where(variants.ContainsKey).Select(id =>
        {
            var v = variants[id];
            var p = v.Product;
            return new QuoteLine(v.Id, p.Id, p.Slug, p.Name, p.Color, v.Size, p.Images.FirstOrDefault() ?? "",
                p.Price, p.CompareAtPrice, wanted[id], v.Stock, p.Price * wanted[id]);
        }).ToList();

        var subtotal = lines.Sum(x => x.LineTotal);
        var (coupon, error) = await FindCouponAsync(couponCode, subtotal, ct);
        var discount = coupon is null ? 0 : CalculateDiscount(coupon, subtotal);
        var shipping = CalculateShipping(subtotal - discount, lines.Count == 0);

        return new Quote(lines, ids.Where(id => !variants.ContainsKey(id)).ToList(), subtotal, discount, shipping,
            subtotal - discount + shipping, coupon?.Code, error, FreeShippingThreshold);
    }

    public static decimal CalculateDiscount(Coupon coupon, decimal subtotal) => coupon.Type switch
    {
        CouponType.Percent => Math.Round(subtotal * coupon.Value / 100, 2, MidpointRounding.AwayFromZero),
        _ => Math.Min(coupon.Value, subtotal),
    };

    public static decimal CalculateShipping(decimal amount, bool isEmpty) =>
        isEmpty || amount >= FreeShippingThreshold ? 0 : ShippingFee;

    private async Task<(Coupon?, string?)> FindCouponAsync(string? code, decimal subtotal, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code)) return (null, null);
        var normalized = code.Trim().ToUpperInvariant();
        var c = await db.Coupons.AsNoTracking().SingleOrDefaultAsync(x => x.Code == normalized && x.IsActive, ct);
        if (c is null) return (null, "Bu indirim kodu geçerli değil.");
        if (c.ExpiresAt < DateTime.UtcNow) return (null, "Bu indirim kodunun süresi dolmuş.");
        if (c.UsedCount >= c.UsageLimit) return (null, "Bu indirim kodunun kullanım hakkı bitmiş.");
        if (subtotal < c.MinSubtotal) return (null, $"Bu kod {c.MinSubtotal:0} TL ve üzeri sepetlerde geçerli.");
        return (c, null);
    }
}
