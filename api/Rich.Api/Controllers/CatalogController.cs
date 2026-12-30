using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Controllers;

public record CategoryDto(string Slug, string Name, List<CategoryDto> Children);

public record ProductCard(
    int Id, string Slug, string Name, string Color, string ColorHex, decimal Price, decimal? CompareAtPrice,
    List<string> Images, bool InStock, DateTime CreatedAt)
{
    public static readonly Expression<Func<Product, ProductCard>> From = p => new ProductCard(
        p.Id, p.Slug, p.Name, p.Color, p.ColorHex, p.Price, p.CompareAtPrice, p.Images,
        p.Variants.Any(v => v.Stock > 0), p.CreatedAt);
}

public record VariantDto(int Id, string Size, int Stock);
public record ReviewDto(int Id, string Author, int Rating, string Comment, DateTime CreatedAt);
public record CrumbDto(string Slug, string Name);

public record ProductDetail(
    int Id, string Slug, string Name, string Description, string Material, string Color, string ColorHex,
    decimal Price, decimal? CompareAtPrice, List<string> Images, CrumbDto Department, CrumbDto Category,
    List<VariantDto> Variants, double? Rating, List<ReviewDto> Reviews, List<ProductCard> Related);

public record ColorFacet(string Name, string Hex);
public record Facets(List<ColorFacet> Colors, List<string> Sizes);
public record ProductPage(List<ProductCard> Items, int Total, int Page, int PageSize, Facets Facets);

public class ProductQuery
{
    public string? Department { get; set; }
    public string? Category { get; set; }
    [StringLength(100)] public string? Q { get; set; }
    public string[] Color { get; set; } = [];
    public string[] Size { get; set; } = [];
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public bool Sale { get; set; }
    public bool InStock { get; set; }
    public string? Sort { get; set; }
    [Range(1, 1000)] public int Page { get; set; } = 1;
    [Range(1, 48)] public int PageSize { get; set; } = 24;
}

public record ReviewRequest(
    [Range(1, 5, ErrorMessage = "1 ile 5 arasında puan verin.")] int Rating,
    [Required(ErrorMessage = "Yorum gerekli."), StringLength(1000, MinimumLength = 10, ErrorMessage = "Yorum 10-1000 karakter olmalı.")] string Comment);

[ApiController, Route("api")]
public class CatalogController(RichDbContext db) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<List<CategoryDto>> Categories(CancellationToken ct)
    {
        var all = await db.Categories.AsNoTracking().OrderBy(x => x.SortOrder).ToListAsync(ct);
        return all.Where(x => x.ParentId is null).Select(d => new CategoryDto(d.Slug, d.Name,
            all.Where(c => c.ParentId == d.Id).Select(c => new CategoryDto(c.Slug, c.Name, [])).ToList())).ToList();
    }

    [HttpGet("products")]
    // Parametrenin adı "q" olamaz: ?q= anahtarı model öneki sanılır ve bütün filtreler yok sayılır.
    public async Task<ProductPage> List([FromQuery] ProductQuery query, CancellationToken ct)
    {
        var scope = db.Products.AsNoTracking().Where(x => x.IsActive);
        if (!string.IsNullOrEmpty(query.Department)) scope = scope.Where(x => x.Category.Parent!.Slug == query.Department);
        if (!string.IsNullOrEmpty(query.Category)) scope = scope.Where(x => x.Category.Slug == query.Category);
        if (query.Sale) scope = scope.Where(x => x.CompareAtPrice != null);
        var words = TurkishText.Fold(query.Q ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8).ToArray();
        foreach (var word in words)
            scope = scope.Where(x => x.SearchText.Contains(word));

        // Filtre seçenekleri filtrelenmemiş kapsamdan gelir; bir renk seçince diğerleri kaybolmaz.
        var colors = await scope.Select(x => new { x.Color, x.ColorHex }).Distinct().OrderBy(x => x.Color).ToListAsync(ct);
        var sizes = await scope.SelectMany(x => x.Variants).GroupBy(v => v.Size)
            .Select(g => new { Size = g.Key, Order = g.Min(v => v.SortOrder) })
            .OrderBy(x => x.Order).ThenBy(x => x.Size).Select(x => x.Size).ToListAsync(ct);

        var filtered = scope;
        if (query.Color.Length > 0) filtered = filtered.Where(x => query.Color.Contains(x.Color));
        if (query.Size.Length > 0) filtered = filtered.Where(x => x.Variants.Any(v => query.Size.Contains(v.Size) && v.Stock > 0));
        if (query.MinPrice is { } min) filtered = filtered.Where(x => x.Price >= min);
        if (query.MaxPrice is { } max) filtered = filtered.Where(x => x.Price <= max);
        if (query.InStock) filtered = filtered.Where(x => x.Variants.Any(v => v.Stock > 0));

        var sorted = query.Sort switch
        {
            "price-asc" => filtered.OrderBy(x => x.Price).ThenBy(x => x.Id),
            "price-desc" => filtered.OrderByDescending(x => x.Price).ThenBy(x => x.Id),
            "newest" => filtered.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
            // Arama metni ürün adıyla başlar: kelimesi adında geçen, yalnızca kategorisinde geçenden önce gelir.
            _ when words.Length > 0 => filtered.OrderBy(x => x.SearchText.IndexOf(words[0])).ThenBy(x => x.Id),
            _ => filtered.OrderByDescending(x => x.IsFeatured).ThenByDescending(x => x.CreatedAt).ThenBy(x => x.Id),
        };
        var items = await sorted.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(ProductCard.From).ToListAsync(ct);
        return new ProductPage(items, await filtered.CountAsync(ct), query.Page, query.PageSize,
            new Facets(colors.DistinctBy(x => x.Color).Select(x => new ColorFacet(x.Color, x.ColorHex)).ToList(), sizes));
    }

    [HttpGet("products/{slug}")]
    public async Task<ProductDetail> Detail(string slug, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().Include(x => x.Category).ThenInclude(x => x.Parent)
            .Include(x => x.Variants).SingleOrDefaultAsync(x => x.Slug == slug && x.IsActive, ct)
            ?? throw ApiException.NotFound("Ürün bulunamadı.");
        var reviews = (await db.Reviews.AsNoTracking().Where(x => x.ProductId == p.Id).OrderByDescending(x => x.CreatedAt)
            .Select(x => new { x.Id, x.User.FullName, x.Rating, x.Comment, x.CreatedAt }).ToListAsync(ct))
            .Select(x => new ReviewDto(x.Id, Mask(x.FullName), x.Rating, x.Comment, x.CreatedAt)).ToList();
        var related = await db.Products.AsNoTracking()
            .Where(x => x.IsActive && x.Id != p.Id && x.Category.ParentId == p.Category.ParentId)
            .OrderByDescending(x => x.CategoryId == p.CategoryId).ThenByDescending(x => x.IsFeatured).ThenBy(x => x.Id)
            .Take(4).Select(ProductCard.From).ToListAsync(ct);
        return new ProductDetail(p.Id, p.Slug, p.Name, p.Description, p.Material, p.Color, p.ColorHex, p.Price,
            p.CompareAtPrice, p.Images, new(p.Category.Parent!.Slug, p.Category.Parent.Name),
            new(p.Category.Slug, p.Category.Name),
            p.Variants.OrderBy(v => v.SortOrder).Select(v => new VariantDto(v.Id, v.Size, v.Stock)).ToList(),
            reviews.Count == 0 ? null : reviews.Average(x => x.Rating), reviews, related);
    }

    [HttpPost("products/{id:int}/reviews"), Authorize]
    public async Task<IActionResult> AddReview(int id, ReviewRequest r, CancellationToken ct)
    {
        var userId = User.UserId();
        if (!await db.OrderItems.AnyAsync(x => x.ProductId == id && x.Order.UserId == userId && x.Order.Status == OrderStatus.Delivered, ct))
            throw new ApiException(403, "Yalnızca satın alıp teslim aldığınız ürünleri değerlendirebilirsiniz.");
        if (await db.Reviews.AnyAsync(x => x.ProductId == id && x.UserId == userId, ct))
            throw ApiException.Conflict("Bu ürünü zaten değerlendirdiniz.");
        db.Reviews.Add(new Review { ProductId = id, UserId = userId, Rating = r.Rating, Comment = r.Comment.Trim() });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>"Ayşe Yılmaz" → "Ayşe Y."</summary>
    private static string Mask(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length < 2 ? name : $"{parts[0]} {parts[^1][0]}.";
    }
}
