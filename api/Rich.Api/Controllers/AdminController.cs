using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Controllers;

public record DailySales(DateOnly Day, decimal Total, int Orders);
public record LowStock(string ProductName, string Color, string Size, int Stock, int ProductId);
public record Dashboard(decimal Revenue30, int Orders30, int PendingOrders, int Customers, List<DailySales> Daily, List<LowStock> LowStock);

public record AdminProductRow(int Id, string Slug, string Name, string Color, string Category, decimal Price, decimal? CompareAtPrice, int Stock, bool IsActive, string Image);
public record VariantInput([Required, StringLength(20)] string Size, [Range(0, 100000, ErrorMessage = "Stok eksi olamaz.")] int Stock);

public record ProductInput(
    [Required(ErrorMessage = "Ürün adı gerekli."), StringLength(120, MinimumLength = 3)] string Name,
    [Required(ErrorMessage = "Açıklama gerekli."), StringLength(2000)] string Description,
    [Required(ErrorMessage = "Malzeme gerekli."), StringLength(200)] string Material,
    [Required(ErrorMessage = "Renk gerekli."), StringLength(40)] string Color,
    [Required, RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Renk kodu #RRGGBB olmalı.")] string ColorHex,
    [Range(1, 1000000, ErrorMessage = "Fiyat 1 TL'den büyük olmalı.")] decimal Price,
    decimal? CompareAtPrice,
    [Required] string CategorySlug,
    [Required, MinLength(1, ErrorMessage = "En az bir görsel gerekli."), MaxLength(8)] List<string> Images,
    bool IsFeatured, bool IsActive,
    [Required, MinLength(1, ErrorMessage = "En az bir beden gerekli."), MaxLength(20)] List<VariantInput> Variants);

public record StatusRequest(OrderStatus Status);

public record CouponDto(int Id, string Code, CouponType Type, decimal Value, decimal MinSubtotal, DateTime? ExpiresAt, int? UsageLimit, int UsedCount, bool IsActive);
public record CouponInput(
    [Required, RegularExpression("^[A-Za-z0-9]{3,20}$", ErrorMessage = "Kod 3-20 harf ya da rakam olmalı.")] string Code,
    CouponType Type, [Range(1, 100000)] decimal Value, [Range(0, 1000000)] decimal MinSubtotal,
    DateTime? ExpiresAt, [Range(1, 1000000)] int? UsageLimit);

[ApiController, Route("api/admin"), Authorize(Roles = nameof(UserRole.Admin))]
public class AdminController(RichDbContext db, OrderService orders) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<Dashboard> Overview(CancellationToken ct)
    {
        var from = DateTime.UtcNow.Date.AddDays(-29);
        var sales = await db.Orders.Where(x => x.CreatedAt >= from && x.Status != OrderStatus.Cancelled)
            .GroupBy(x => x.CreatedAt.Date).Select(g => new { Day = g.Key, Total = g.Sum(x => x.Total), Count = g.Count() })
            .ToDictionaryAsync(x => x.Day, ct);
        var daily = Enumerable.Range(0, 30).Select(i => from.AddDays(i))
            .Select(d => sales.TryGetValue(d, out var s) ? new DailySales(DateOnly.FromDateTime(d), s.Total, s.Count) : new DailySales(DateOnly.FromDateTime(d), 0, 0))
            .ToList();
        var low = await db.Variants.Where(x => x.Stock <= 3 && x.Product.IsActive).OrderBy(x => x.Stock).ThenBy(x => x.Product.Name).Take(12)
            .Select(x => new LowStock(x.Product.Name, x.Product.Color, x.Size, x.Stock, x.ProductId)).ToListAsync(ct);
        return new Dashboard(daily.Sum(x => x.Total), daily.Sum(x => x.Orders),
            await db.Orders.CountAsync(x => x.Status == OrderStatus.Received || x.Status == OrderStatus.Preparing, ct),
            await db.Users.CountAsync(x => x.Role == UserRole.Customer, ct), daily, low);
    }

    [HttpGet("products")]
    public Task<List<AdminProductRow>> Products(string? q, CancellationToken ct)
    {
        var query = db.Products.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q)) { var f = TurkishText.Fold(q.Trim()); query = query.Where(x => x.SearchText.Contains(f)); }
        return query.OrderByDescending(x => x.Id).Select(x => new AdminProductRow(x.Id, x.Slug, x.Name, x.Color,
            x.Category.Parent!.Name + " / " + x.Category.Name, x.Price, x.CompareAtPrice, x.Variants.Sum(v => v.Stock),
            x.IsActive, x.Images.FirstOrDefault() ?? "")).ToListAsync(ct);
    }

    [HttpGet("products/{id:int}")]
    public async Task<ProductInput> Product(int id, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().Include(x => x.Category).Include(x => x.Variants)
            .SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw ApiException.NotFound("Ürün bulunamadı.");
        return new ProductInput(p.Name, p.Description, p.Material, p.Color, p.ColorHex, p.Price, p.CompareAtPrice,
            p.Category.Slug, p.Images, p.IsFeatured, p.IsActive,
            p.Variants.OrderBy(v => v.SortOrder).Select(v => new VariantInput(v.Size, v.Stock)).ToList());
    }

    [HttpPost("products")]
    public async Task<object> Create(ProductInput r, CancellationToken ct)
    {
        var slug = TurkishText.Slug($"{r.Name} {r.Color}");
        for (var (candidate, n) = (slug, 2); await db.Products.AnyAsync(x => x.Slug == slug, ct); n++) slug = $"{candidate}-{n}";
        var p = new Product { Slug = slug, Name = "", Description = "", Material = "", Color = "", ColorHex = "" };
        await ApplyAsync(p, r, ct);
        db.Products.Add(p);
        await db.SaveChangesAsync(ct);
        return new { p.Id };
    }

    [HttpPut("products/{id:int}")]
    public async Task<IActionResult> Update(int id, ProductInput r, CancellationToken ct)
    {
        var p = await db.Products.Include(x => x.Variants).SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw ApiException.NotFound("Ürün bulunamadı.");
        await ApplyAsync(p, r, ct);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("orders")]
    public async Task<List<OrderDto>> Orders(OrderStatus? status, CancellationToken ct)
    {
        var list = await db.Orders.AsNoTracking().Include(x => x.Items).Include(x => x.Events).AsSplitQuery()
            .Where(x => status == null || x.Status == status).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Take(100).ToListAsync(ct);
        return list.Select(OrderDto.From).ToList();
    }

    [HttpPut("orders/{number}/status")]
    public async Task<IActionResult> SetStatus(string number, StatusRequest r, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(x => x.Items).SingleOrDefaultAsync(x => x.Number == number, ct)
            ?? throw ApiException.NotFound("Sipariş bulunamadı.");
        await orders.ChangeStatusAsync(order, r.Status, ct);
        return NoContent();
    }

    [HttpGet("coupons")]
    public Task<List<CouponDto>> Coupons(CancellationToken ct) => db.Coupons.AsNoTracking().OrderByDescending(x => x.Id)
        .Select(x => new CouponDto(x.Id, x.Code, x.Type, x.Value, x.MinSubtotal, x.ExpiresAt, x.UsageLimit, x.UsedCount, x.IsActive)).ToListAsync(ct);

    [HttpPost("coupons")]
    public async Task<IActionResult> CreateCoupon(CouponInput r, CancellationToken ct)
    {
        if (r.Type == CouponType.Percent && r.Value > 90) throw ApiException.Invalid("Yüzde indirimi en fazla 90 olabilir.");
        var code = r.Code.ToUpperInvariant();
        if (await db.Coupons.AnyAsync(x => x.Code == code, ct)) throw ApiException.Conflict("Bu kod zaten var.");
        db.Coupons.Add(new Coupon
        {
            Code = code, Type = r.Type, Value = r.Value, MinSubtotal = r.MinSubtotal,
            ExpiresAt = r.ExpiresAt?.ToUniversalTime(), UsageLimit = r.UsageLimit,
        });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPut("coupons/{id:int}/active")]
    public async Task<IActionResult> ToggleCoupon(int id, [FromBody] bool active, CancellationToken ct)
    {
        await db.Coupons.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, active), ct);
        return NoContent();
    }

    private async Task ApplyAsync(Product p, ProductInput r, CancellationToken ct)
    {
        if (r.CompareAtPrice is { } old && old <= r.Price) throw ApiException.Invalid("İndirimsiz fiyat, satış fiyatından yüksek olmalı.");
        if (r.Images.Any(x => !Uri.TryCreate(x, UriKind.Absolute, out var u) || u.Scheme != "https"))
            throw ApiException.Invalid("Görsel adresleri https:// ile başlamalı.");
        if (r.Variants.Select(x => x.Size.Trim()).Distinct().Count() != r.Variants.Count) throw ApiException.Invalid("Aynı beden iki kez girilmiş.");
        var category = await db.Categories.Include(x => x.Parent).SingleOrDefaultAsync(x => x.Slug == r.CategorySlug && x.ParentId != null, ct)
            ?? throw ApiException.Invalid("Kategori bulunamadı.");

        (p.Name, p.Description, p.Material, p.Color, p.ColorHex) = (r.Name.Trim(), r.Description.Trim(), r.Material.Trim(), r.Color.Trim(), r.ColorHex);
        (p.Price, p.CompareAtPrice, p.IsFeatured, p.IsActive, p.Images) = (r.Price, r.CompareAtPrice, r.IsFeatured, r.IsActive, r.Images);
        p.CategoryId = category.Id;
        p.SearchText = SearchTextFor(p, category);

        p.Variants.RemoveAll(v => r.Variants.All(x => x.Size.Trim() != v.Size));
        foreach (var input in r.Variants)
        {
            var size = input.Size.Trim();
            var variant = p.Variants.Find(v => v.Size == size);
            if (variant is null) p.Variants.Add(variant = new ProductVariant { Size = size });
            (variant.Stock, variant.SortOrder) = (input.Stock, Seeder.SizeRank(size));
        }
    }

    public static string SearchTextFor(Product p, Category c) =>
        TurkishText.Fold($"{p.Name} {p.Color} {c.Name} {c.Parent?.Name} {p.Material}");
}
