using Microsoft.EntityFrameworkCore;
using Rich.Api.Domain;

namespace Rich.Api.Data;

public class RichDbContext(DbContextOptions<RichDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductVariant> Variants => Set<ProductVariant>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<decimal>().HavePrecision(10, 2);
        builder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(x => x.Email).IsUnique();
        b.Entity<RefreshToken>().HasIndex(x => x.TokenHash).IsUnique();
        b.Entity<Address>().HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Category>().HasIndex(x => x.Slug).IsUnique();
        b.Entity<Coupon>().HasIndex(x => x.Code).IsUnique();

        b.Entity<Product>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasOne(x => x.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Products_Price", "\"Price\" > 0"));
        });

        b.Entity<ProductVariant>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.Size }).IsUnique();
            // Uygulama hatası olsa bile veritabanı eksi stoğa izin vermez.
            e.ToTable(t => t.HasCheckConstraint("CK_Variants_Stock", "\"Stock\" >= 0"));
        });

        b.Entity<Favorite>(e =>
        {
            e.HasKey(x => new { x.UserId, x.ProductId });
            e.HasOne<User>().WithMany().HasForeignKey(x => x.UserId);
        });

        b.Entity<Review>(e =>
        {
            e.HasIndex(x => new { x.ProductId, x.UserId }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Reviews_Rating", "\"Rating\" BETWEEN 1 AND 5"));
        });

        b.Entity<Order>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.User).WithMany().OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<OrderItem>().HasOne<ProductVariant>().WithMany()
            .HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.SetNull);
    }
}
