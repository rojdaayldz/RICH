using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Controllers;

public record CartLineRequest([Range(1, int.MaxValue)] int VariantId, [Range(1, 10, ErrorMessage = "Bir üründen en fazla 10 adet alınabilir.")] int Quantity);

public record QuoteRequest([Required, MaxLength(50)] List<CartLineRequest> Lines, [StringLength(40)] string? CouponCode);

public record AddressFields(
    [Required(ErrorMessage = "Ad soyad gerekli."), StringLength(100)] string FullName,
    [Required(ErrorMessage = "Telefon gerekli."), RegularExpression(@"^0?5\d{9}$", ErrorMessage = "Telefonu 05XXXXXXXXX biçiminde girin.")] string Phone,
    [Required(ErrorMessage = "İl gerekli."), StringLength(50)] string City,
    [Required(ErrorMessage = "İlçe gerekli."), StringLength(50)] string District,
    [Required(ErrorMessage = "Açık adres gerekli."), StringLength(300, MinimumLength = 10, ErrorMessage = "Açık adres en az 10 karakter olmalı.")] string Line);

public record CheckoutRequest(
    [Required, MinLength(1, ErrorMessage = "Sepetiniz boş."), MaxLength(50)] List<CartLineRequest> Lines,
    [StringLength(40)] string? CouponCode,
    [Required(ErrorMessage = "E-posta gerekli."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), StringLength(200)] string Email,
    [Required] AddressFields Address, PaymentMethod PaymentMethod, [StringLength(100)] string? PaymentToken,
    decimal ExpectedTotal, Guid IdempotencyKey);

public record OrderItemDto(int ProductId, string Slug, string Name, string Color, string Size, string Image, decimal UnitPrice, int Quantity);
public record OrderEventDto(OrderStatus Status, DateTime At);

public record OrderDto(
    string Number, OrderStatus Status, DateTime CreatedAt, string Email, string FullName, string Phone, string City,
    string District, string AddressLine, PaymentMethod PaymentMethod, decimal Subtotal, decimal Discount,
    decimal Shipping, decimal Total, string? CouponCode, List<OrderItemDto> Items, List<OrderEventDto> Events,
    OrderStatus[] NextStatuses)
{
    public static OrderDto From(Order o) => new(
        o.Number, o.Status, o.CreatedAt, o.Email, o.FullName, o.Phone, o.City, o.District, o.AddressLine,
        o.PaymentMethod, o.Subtotal, o.Discount, o.Shipping, o.Total, o.CouponCode,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.ProductSlug, i.ProductName, i.Color, i.Size, i.Image, i.UnitPrice, i.Quantity)).ToList(),
        o.Events.OrderBy(e => e.At).Select(e => new OrderEventDto(e.Status, e.At)).ToList(),
        OrderService.NextStatuses(o.Status));
}

public record TrackRequest([Required] string Number, [Required] string Email);

[ApiController, Route("api")]
public class OrdersController(RichDbContext db, PricingService pricing, OrderService orders) : ControllerBase
{
    [HttpPost("cart/quote")]
    public Task<Quote> Quote(QuoteRequest r, CancellationToken ct) =>
        pricing.QuoteAsync(r.Lines.Select(x => new CartLine(x.VariantId, x.Quantity)), r.CouponCode, ct);

    [HttpPost("orders")]
    public async Task<OrderDto> Place(CheckoutRequest r, CancellationToken ct)
    {
        if (r.IdempotencyKey == Guid.Empty) throw ApiException.Invalid("Sipariş anahtarı eksik.");
        var a = r.Address;
        return OrderDto.From(await orders.PlaceAsync(new PlaceOrder(
            r.Lines.Select(x => new CartLine(x.VariantId, x.Quantity)).ToList(), r.CouponCode, r.Email,
            new ShippingInfo(a.FullName, a.Phone, a.City, a.District, a.Line), r.PaymentMethod, r.PaymentToken,
            r.ExpectedTotal, r.IdempotencyKey), User.UserIdOrNull(), ct));
    }

    [HttpGet("orders"), Authorize]
    public async Task<List<OrderDto>> Mine(CancellationToken ct)
    {
        var userId = User.UserId();
        var list = await Full().Where(x => x.UserId == userId).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
        return list.Select(OrderDto.From).ToList();
    }

    [HttpGet("orders/{number}"), Authorize]
    public async Task<OrderDto> One(string number, CancellationToken ct) => OrderDto.From(await FindMineAsync(number, ct));

    [HttpPost("orders/{number}/cancel"), Authorize]
    public async Task<OrderDto> Cancel(string number, CancellationToken ct)
    {
        await orders.ChangeStatusAsync(await FindMineAsync(number, ct), OrderStatus.Cancelled, ct);
        return OrderDto.From(await FindMineAsync(number, ct));
    }

    /// <summary>Misafir siparişi: numara ve e-posta birlikte eşleşmeli.</summary>
    [HttpPost("orders/track"), EnableRateLimiting("auth")]
    public async Task<OrderDto> Track(TrackRequest r, CancellationToken ct)
    {
        var number = r.Number.Trim().ToUpperInvariant();
        var email = AuthService.NormalizeEmail(r.Email);
        return OrderDto.From(await Full().SingleOrDefaultAsync(x => x.Number == number && x.Email == email, ct)
            ?? throw ApiException.NotFound("Bu bilgilerle eşleşen bir sipariş bulunamadı."));
    }

    private IQueryable<Order> Full() => db.Orders.AsNoTracking().Include(x => x.Items).Include(x => x.Events).AsSplitQuery();

    private async Task<Order> FindMineAsync(string number, CancellationToken ct)
    {
        var userId = User.UserId();
        return await Full().SingleOrDefaultAsync(x => x.Number == number && x.UserId == userId, ct)
            ?? throw ApiException.NotFound("Sipariş bulunamadı.");
    }
}
