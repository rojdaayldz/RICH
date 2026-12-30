using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Controllers;
using Rich.Api.Domain;
using Rich.Api.Services;
using static Rich.Api.Tests.ApiFixture;

namespace Rich.Api.Tests;

public class ApiTests(ApiFixture api) : IClassFixture<ApiFixture>
{
    private static async Task<T> Read<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"{(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static Task<HttpResponseMessage> Order(HttpClient c, CheckoutRequest r) => c.PostAsJsonAsync("/api/orders", r, Json);

    [Theory]
    [InlineData("gömlek")]
    [InlineData("GOMLEK")]
    [InlineData("Gömlek beyaz")]
    public async Task Arama_turkce_karakter_ve_buyuk_harften_bagimsiz(string q)
    {
        var page = await api.CreateClient().GetFromJsonAsync<ProductPage>($"/api/products?q={Uri.EscapeDataString(q)}", Json);
        Assert.Contains(page!.Items, x => x.Name == "Oversize Poplin Gömlek");
        Assert.Contains("Gömlek", page.Items[0].Name);
    }

    [Fact]
    public async Task Filtreler_birlikte_uygulanir()
    {
        var page = await api.CreateClient().GetFromJsonAsync<ProductPage>("/api/products?department=erkek&color=Lacivert&color=Camel&maxPrice=6000&sort=price-asc", Json);
        Assert.NotEmpty(page!.Items);
        Assert.All(page.Items, x => { Assert.Contains(x.Color, new[] { "Lacivert", "Camel" }); Assert.True(x.Price <= 6000); });
        Assert.True(page.Facets.Colors.Count > 2);
    }

    [Fact]
    public async Task Siparis_stogu_dusurur_ve_kargo_ekler()
    {
        var v = await api.NewVariantAsync(5);
        var order = await Read<OrderDto>(await Order(api.CreateClient(), Checkout(v.Id, 1, 1079.90m)));
        Assert.Equal((1000m, 79.90m, 1079.90m), (order.Subtotal, order.Shipping, order.Total));
        Assert.Equal(4, await api.StockAsync(v.Id));
    }

    [Fact]
    public async Task Istemcinin_gonderdigi_tutar_kabul_edilmez()
    {
        var v = await api.NewVariantAsync(5);
        Assert.Equal(HttpStatusCode.Conflict, (await Order(api.CreateClient(), Checkout(v.Id, 1, 1m))).StatusCode);
        Assert.Equal(5, await api.StockAsync(v.Id));
    }

    [Fact]
    public async Task Reddedilen_odeme_stogu_ve_kuponu_geri_alir()
    {
        var v = await api.NewVariantAsync(5, 2000);
        await api.DbAsync(async db => { db.Coupons.Add(new Coupon { Code = "GERIAL", Value = 10, UsageLimit = 1 }); return await db.SaveChangesAsync(); });
        var r = await Order(api.CreateClient(), Checkout(v.Id, 1, 1800, "tok_test_insufficient", "GERIAL"));
        Assert.Equal(HttpStatusCode.PaymentRequired, r.StatusCode);
        Assert.Equal(5, await api.StockAsync(v.Id));
        Assert.Equal(0, await api.DbAsync(db => db.Coupons.Where(x => x.Code == "GERIAL").Select(x => x.UsedCount).SingleAsync()));
        Assert.False(await api.DbAsync(db => db.OrderItems.AnyAsync(x => x.VariantId == v.Id)));
    }

    [Fact]
    public async Task Es_zamanli_siparislerde_stok_asilmaz()
    {
        var v = await api.NewVariantAsync(3, 2000);
        var client = api.CreateClient();
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Order(client, Checkout(v.Id, 1, 2000))));
        Assert.Equal(3, results.Count(x => x.IsSuccessStatusCode));
        Assert.Equal(9, results.Count(x => x.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(0, await api.StockAsync(v.Id));
    }

    [Fact]
    public async Task Ayni_anahtarla_gelen_istekler_tek_siparis_acar()
    {
        var v = await api.NewVariantAsync(10, 2000);
        var client = api.CreateClient();
        var request = Checkout(v.Id, 1, 2000);
        var numbers = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ => (await Read<OrderDto>(await Order(client, request))).Number));
        Assert.Single(numbers.Distinct());
        Assert.Equal(9, await api.StockAsync(v.Id));
    }

    [Fact]
    public async Task Iptal_stogu_iade_eder_ve_ikinci_iptal_reddedilir()
    {
        var v = await api.NewVariantAsync(5, 2000);
        var client = await api.CustomerAsync();
        var order = await Read<OrderDto>(await Order(client, Checkout(v.Id, 2, 4000)));
        Assert.Equal(3, await api.StockAsync(v.Id));
        var cancelled = await Read<OrderDto>(await client.PostAsync($"/api/orders/{order.Number}/cancel", null));
        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.Equal(5, await api.StockAsync(v.Id));
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsync($"/api/orders/{order.Number}/cancel", null)).StatusCode);
        Assert.Equal(5, await api.StockAsync(v.Id));
    }

    [Fact]
    public async Task Baskasinin_siparisi_gorulemez()
    {
        var v = await api.NewVariantAsync(5, 2000);
        var order = await Read<OrderDto>(await Order(await api.CustomerAsync(), Checkout(v.Id, 1, 2000)));
        var other = await api.CustomerAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/orders/{order.Number}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/orders/{order.Number}/cancel", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("/api/orders/track", new TrackRequest(order.Number, "yanlis@test.local"))).StatusCode);
        Assert.True((await other.PostAsJsonAsync("/api/orders/track", new TrackRequest(order.Number, "Misafir@test.local"))).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Yorum_yalniz_teslim_alinan_urune_yazilir()
    {
        var v = await api.NewVariantAsync(5, 2000);
        var (customer, admin) = (await api.CustomerAsync(), await api.AdminAsync());
        var order = await Read<OrderDto>(await Order(customer, Checkout(v.Id, 1, 2000)));
        var review = new ReviewRequest(5, "Kumaşı kalın, bedeni tam oldu.");
        Task<HttpResponseMessage> Send() => customer.PostAsJsonAsync($"/api/products/{v.ProductId}/reviews", review);

        Assert.Equal(HttpStatusCode.Forbidden, (await Send()).StatusCode);
        foreach (var s in new[] { OrderStatus.Preparing, OrderStatus.Shipped, OrderStatus.Delivered })
            Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/admin/orders/{order.Number}/status", new StatusRequest(s), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send()).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send()).StatusCode);
    }

    [Fact]
    public async Task Yonetim_uclari_musteriye_kapali()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await api.CustomerAsync()).GetAsync("/api/admin/dashboard")).StatusCode);
        Assert.True((await (await api.AdminAsync()).GetAsync("/api/admin/dashboard")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Oturum_yenilenir_cikista_gecersiz_olur()
    {
        var client = await api.CustomerAsync();
        Assert.True((await client.PostAsync("/api/auth/refresh", null)).IsSuccessStatusCode);
        Assert.True((await client.GetAsync("/api/orders")).IsSuccessStatusCode);
        await client.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task Yonetici_urun_ekler_ve_magazada_gorunur()
    {
        var admin = await api.AdminAsync();
        var input = new ProductInput("Şık Keten Şort", "Açıklama", "%100 keten", "Yeşil", "#2f6b4f", 900, 1200, "erkek-alt",
            ["https://example.com/a.jpg"], false, true, [new("M", 3), new("L", 0)]);
        Assert.True((await admin.PostAsJsonAsync("/api/admin/products", input, Json)).IsSuccessStatusCode);
        var p = await api.CreateClient().GetFromJsonAsync<ProductDetail>("/api/products/sik-keten-sort-yesil", Json);
        Assert.Equal(["M", "L"], p!.Variants.Select(x => x.Size));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/admin/products", input with { CompareAtPrice = 800 }, Json)).StatusCode);
    }

    [Fact]
    public async Task Hesap_silinince_siparis_kaydi_kalir()
    {
        var v = await api.NewVariantAsync(5, 2000);
        var client = await api.CustomerAsync();
        var order = await Read<OrderDto>(await Order(client, Checkout(v.Id, 1, 2000)));
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/account/delete", new DeleteAccountRequest("sifre12345"))).StatusCode);
        Assert.Null(await api.DbAsync(db => db.Orders.Where(x => x.Number == order.Number).Select(x => x.UserId).SingleAsync()));
    }
}

public class ConnectionStringTests
{
    [Fact]
    public void Postgres_adresi_cevrilir()
    {
        var b = new Npgsql.NpgsqlConnectionStringBuilder(Rich.Api.Data.ConnectionStrings.Normalize("postgresql://ali:p%40ss%3Bx@db.example.com/rich?sslmode=require"));
        Assert.Equal(("db.example.com", 5432, "rich", "ali", "p@ss;x", Npgsql.SslMode.Require), (b.Host, b.Port, b.Database, b.Username, b.Password, b.SslMode));
        Assert.Equal("Host=x", Rich.Api.Data.ConnectionStrings.Normalize("Host=x"));
    }
}

public class PricingTests
{
    [Theory]
    [InlineData(CouponType.Percent, 10, 999.95, 100.00)]
    [InlineData(CouponType.Amount, 250, 2500, 250)]
    [InlineData(CouponType.Amount, 250, 100, 100)]
    public void Indirim_yuvarlanir_ve_tutari_asmaz(CouponType type, decimal value, decimal subtotal, decimal expected) =>
        Assert.Equal(expected, PricingService.CalculateDiscount(new Coupon { Code = "X", Type = type, Value = value }, subtotal));

    [Theory]
    [InlineData(1499.99, 79.90)]
    [InlineData(1500, 0)]
    public void Kargo_esigi(decimal amount, decimal expected) =>
        Assert.Equal(expected, PricingService.CalculateShipping(amount, false));
}
