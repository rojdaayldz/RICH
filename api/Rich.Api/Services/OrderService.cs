using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rich.Api.Data;
using Rich.Api.Domain;

namespace Rich.Api.Services;

public record ShippingInfo(string FullName, string Phone, string City, string District, string Line);

public record PlaceOrder(
    List<CartLine> Lines, string? CouponCode, string Email, ShippingInfo Address, PaymentMethod PaymentMethod,
    string? PaymentToken, decimal ExpectedTotal, Guid IdempotencyKey);

public class OrderService(RichDbContext db, PricingService pricing, IPaymentProvider payments)
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Transitions = new()
    {
        [OrderStatus.Received] = [OrderStatus.Preparing, OrderStatus.Cancelled],
        [OrderStatus.Preparing] = [OrderStatus.Shipped, OrderStatus.Cancelled],
        [OrderStatus.Shipped] = [OrderStatus.Delivered],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = [],
    };

    public static OrderStatus[] NextStatuses(OrderStatus status) => Transitions[status];

    public async Task<Order> PlaceAsync(PlaceOrder request, int? userId, CancellationToken ct)
    {
        if (await FindByKeyAsync(request.IdempotencyKey, ct) is { } existing) return existing;

        var quote = await pricing.QuoteAsync(request.Lines, request.CouponCode, ct);
        if (quote.Lines.Count == 0) throw ApiException.Invalid("Sepetiniz boş.");
        if (quote.CouponError is not null) throw ApiException.Conflict(quote.CouponError, "coupon");
        if (quote.HasStockProblem) throw StockConflict();
        if (quote.Total != request.ExpectedTotal)
            throw ApiException.Conflict("Sepetinizdeki fiyatlar güncellendi. Yeni tutarı kontrol edip tekrar onaylayın.", "price");

        var order = new Order
        {
            Number = NewNumber(),
            IdempotencyKey = request.IdempotencyKey,
            UserId = userId,
            Email = AuthService.NormalizeEmail(request.Email),
            FullName = request.Address.FullName.Trim(),
            Phone = request.Address.Phone.Trim(),
            City = request.Address.City.Trim(),
            District = request.Address.District.Trim(),
            AddressLine = request.Address.Line.Trim(),
            PaymentMethod = request.PaymentMethod,
            Subtotal = quote.Subtotal,
            Discount = quote.Discount,
            Shipping = quote.Shipping,
            Total = quote.Total,
            CouponCode = quote.CouponCode,
            Events = [new OrderEvent { Status = OrderStatus.Received }],
            Items = quote.Lines.Select(l => new OrderItem
            {
                VariantId = l.VariantId, ProductId = l.ProductId, ProductSlug = l.Slug, ProductName = l.Name,
                Color = l.Color, Size = l.Size, Image = l.Image, UnitPrice = l.UnitPrice, Quantity = l.Quantity,
            }).ToList(),
        };

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            // Önce sipariş yazılır: aynı anahtarla gelen eşzamanlı istek burada benzersiz indekste bekler.
            db.Orders.Add(order);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return await FindByKeyAsync(request.IdempotencyKey, ct)
                ?? throw ApiException.Conflict("Sipariş oluşturulamadı, lütfen tekrar deneyin.");
        }

        // Koşullu UPDATE: son ürünü iki kişi aynı anda alamaz. Sabit sıra kilitlenmeyi (deadlock) önler.
        foreach (var line in quote.Lines.OrderBy(x => x.VariantId))
        {
            var updated = await db.Variants
                .Where(x => x.Id == line.VariantId && x.Stock >= line.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Stock, x => x.Stock - line.Quantity), ct);
            if (updated == 0) throw StockConflict();
        }

        if (quote.CouponCode is not null)
        {
            var used = await db.Coupons
                .Where(x => x.Code == quote.CouponCode && (x.UsageLimit == null || x.UsedCount < x.UsageLimit))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedCount, x => x.UsedCount + 1), ct);
            if (used == 0) throw ApiException.Conflict("Bu indirim kodunun kullanım hakkı bitmiş.", "coupon");
        }

        // Ödeme en sonda: reddedilirse işlem geri alınır, stok ve kupon eski hâline döner.
        if (request.PaymentMethod == PaymentMethod.Card)
        {
            var result = await payments.ChargeAsync(request.PaymentToken ?? "", order.Total, order.Number, ct);
            if (!result.Success) throw new ApiException(402, result.Error!, "payment");
            order.PaymentReference = result.Reference;
            await db.SaveChangesAsync(CancellationToken.None);
        }

        await tx.CommitAsync(CancellationToken.None);
        return order;
    }

    public async Task ChangeStatusAsync(Order order, OrderStatus next, CancellationToken ct)
    {
        var current = order.Status;
        if (!Transitions[current].Contains(next))
            throw ApiException.Conflict("Sipariş bu duruma geçirilemez.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Orders.Where(x => x.Id == order.Id && x.Status == current)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, next), ct);
        if (changed == 0) throw ApiException.Conflict("Sipariş az önce güncellendi. Sayfayı yenileyin.");

        db.Set<OrderEvent>().Add(new OrderEvent { OrderId = order.Id, Status = next });
        await db.SaveChangesAsync(ct);

        if (next == OrderStatus.Cancelled)
        {
            foreach (var item in order.Items.Where(x => x.VariantId != null).OrderBy(x => x.VariantId))
                await db.Variants.Where(x => x.Id == item.VariantId)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Stock, x => x.Stock + item.Quantity), ct);
            if (order.CouponCode is not null)
                await db.Coupons.Where(x => x.Code == order.CouponCode && x.UsedCount > 0)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedCount, x => x.UsedCount - 1), ct);
            if (order.PaymentReference is not null)
                await payments.RefundAsync(order.PaymentReference, order.Total, ct);
        }
        await tx.CommitAsync(CancellationToken.None);
    }

    private Task<Order?> FindByKeyAsync(Guid key, CancellationToken ct) =>
        db.Orders.AsNoTracking().Include(x => x.Items).Include(x => x.Events)
            .SingleOrDefaultAsync(x => x.IdempotencyKey == key, ct);

    private static ApiException StockConflict() =>
        ApiException.Conflict("Sepetinizdeki bazı ürünlerin stoğu yetersiz kaldı. Sepetinizi kontrol edin.", "stock");

    // Karışan karakterler (0/O, 1/I) yok; numara telefonda okunabilir ve tahmin edilemez.
    private static string NewNumber() =>
        $"RC{DateTime.UtcNow:yyMMdd}-{RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZ23456789", 6)}";
}
