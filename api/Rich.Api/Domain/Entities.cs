namespace Rich.Api.Domain;

public enum UserRole { Customer, Admin }

public enum OrderStatus { Received, Preparing, Shipped, Delivered, Cancelled }

public enum PaymentMethod { Card, CashOnDelivery }

public enum CouponType { Percent, Amount }

public class User
{
    public int Id { get; set; }
    public required string FullName { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public string? Phone { get; set; }
    public UserRole Role { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Yalnızca özeti saklanır; veritabanı sızsa bile oturum açmaya yaramaz.</summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public required string TokenHash { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
}

public class Address
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public required string Title { get; set; }
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public required string City { get; set; }
    public required string District { get; set; }
    public required string Line { get; set; }
}

/// <summary>İki seviyeli ağaç: reyon (Kadın) ve altındaki kategori (Elbise).</summary>
public class Category
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public int SortOrder { get; set; }
    public int? ParentId { get; set; }
    public Category? Parent { get; set; }
}

public class Product
{
    public int Id { get; set; }
    public required string Slug { get; set; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public required string Material { get; set; }
    public required string Color { get; set; }
    public required string ColorHex { get; set; }
    public decimal Price { get; set; }
    /// <summary>Doluysa ürün indirimdedir ve üstü çizili fiyat olarak gösterilir.</summary>
    public decimal? CompareAtPrice { get; set; }
    public List<string> Images { get; set; } = [];
    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Türkçe karakterleri sadeleştirilmiş arama metni (bkz. TurkishText).</summary>
    public string SearchText { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public List<ProductVariant> Variants { get; set; } = [];
    public List<Review> Reviews { get; set; } = [];
}

/// <summary>Stok beden bazında tutulur.</summary>
public class ProductVariant
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string Size { get; set; }
    public int SortOrder { get; set; }
    public int Stock { get; set; }
}

public class Favorite
{
    public int UserId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Review
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int Rating { get; set; }
    public required string Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Coupon
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public CouponType Type { get; set; }
    public decimal Value { get; set; }
    public decimal MinSubtotal { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Order
{
    public int Id { get; set; }
    public required string Number { get; set; }
    /// <summary>İstemcinin ürettiği anahtar: çift tıklama ya da yeniden deneme ikinci sipariş açmaz.</summary>
    public Guid IdempotencyKey { get; set; }
    /// <summary>Misafir siparişlerinde boştur.</summary>
    public int? UserId { get; set; }
    public User? User { get; set; }
    public required string Email { get; set; }
    public required string FullName { get; set; }
    public required string Phone { get; set; }
    public required string City { get; set; }
    public required string District { get; set; }
    public required string AddressLine { get; set; }
    public OrderStatus Status { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? PaymentReference { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Shipping { get; set; }
    public decimal Total { get; set; }
    public string? CouponCode { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<OrderItem> Items { get; set; } = [];
    public List<OrderEvent> Events { get; set; } = [];
}

/// <summary>Ürünün satın alma anındaki kopyası; sonraki fiyat değişikliği geçmiş siparişi etkilemez.</summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int? VariantId { get; set; }
    public int ProductId { get; set; }
    public required string ProductSlug { get; set; }
    public required string ProductName { get; set; }
    public required string Color { get; set; }
    public required string Size { get; set; }
    public required string Image { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
}

public class OrderEvent
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public OrderStatus Status { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
}
