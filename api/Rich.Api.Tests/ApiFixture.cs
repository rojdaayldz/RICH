using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rich.Api.Controllers;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Tests;

/// <summary>Uygulamayı gerçek PostgreSQL üzerinde, her çalıştırmada yeni ve sonunda silinen bir veritabanıyla açar.</summary>
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.local", AdminPassword = "Admin!Test2026";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var server = Environment.GetEnvironmentVariable("TEST_DB") ?? "Host=localhost;Port=5434;Username=rich;Password=rich_dev";
        builder.UseSetting("ConnectionStrings:Default", $"{server};Database=rich_test_{Guid.NewGuid():N}");
        builder.UseSetting("RateLimit:AuthPerMinute", "10000");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
    }

    public Task InitializeAsync() { _ = Server; return Task.CompletedTask; }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DbAsync(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
    }

    public async Task<T> DbAsync<T>(Func<RichDbContext, Task<T>> work)
    {
        using var scope = Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<RichDbContext>());
    }

    /// <summary>Testler birbirinin stoğunu tüketmesin diye her test kendi ürününü açar.</summary>
    public Task<ProductVariant> NewVariantAsync(int stock, decimal price = 1000) => DbAsync(async db =>
    {
        var v = new ProductVariant
        {
            Size = "M", Stock = stock,
            Product = new Product
            {
                Slug = $"test-{Guid.NewGuid():N}", Name = "Test Ürünü", Description = "x", Material = "x", Color = "Siyah", ColorHex = "#000000",
                Price = price, Images = ["https://example.com/a.jpg"], CategoryId = (await db.Categories.FirstAsync(x => x.ParentId != null)).Id,
            },
        };
        db.Variants.Add(v);
        await db.SaveChangesAsync();
        return v;
    });

    public Task<int> StockAsync(int variantId) => DbAsync(db => db.Variants.Where(x => x.Id == variantId).Select(x => x.Stock).SingleAsync());

    public async Task<HttpClient> CustomerAsync()
    {
        var client = CreateClient();
        (await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("Deneme Müşteri", $"{Guid.NewGuid():N}@test.local", "sifre12345"))).EnsureSuccessStatusCode();
        return client;
    }

    public async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(AdminEmail, AdminPassword))).EnsureSuccessStatusCode();
        return client;
    }

    public static CheckoutRequest Checkout(int variantId, int quantity, decimal total, string token = "tok_test_success", string? coupon = null, Guid? key = null) =>
        new([new CartLineRequest(variantId, quantity)], coupon, "misafir@test.local",
            new AddressFields("Misafir Müşteri", "05551112233", "Isparta", "Merkez", "Deneme Mah. 1. Sokak No: 2"),
            PaymentMethod.Card, token, total, key ?? Guid.NewGuid());
}
