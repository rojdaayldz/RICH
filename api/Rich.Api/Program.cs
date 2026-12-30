using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Rich.Api.Controllers;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key en az 32 karakter olmalı (ortam değişkeni: Jwt__Key).");

builder.Services.AddSingleton(jwt);
var connection = config.GetConnectionString("Default") is { Length: > 0 } configured ? configured : config["DATABASE_URL"];
if (string.IsNullOrEmpty(connection))
    throw new InvalidOperationException("Veritabanı adresi yok: DATABASE_URL ya da ConnectionStrings__Default tanımlayın.");
builder.Services.AddDbContext<RichDbContext>(o => o.UseNpgsql(ConnectionStrings.Normalize(connection)));
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<PricingService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddSingleton<IPaymentProvider, DemoPaymentProvider>();
builder.Services.AddScoped<Seeder>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddDbContextCheck<RichDbContext>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = jwt.Issuer,
        ValidAudience = jwt.Issuer,
        IssuerSigningKey = jwt.SigningKey(),
        RoleClaimType = "role",
        ClockSkew = TimeSpan.FromSeconds(30),
    };
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = c =>
        {
            c.Token = c.Request.Cookies[AuthController.AccessCookie];
            return Task.CompletedTask;
        },
    };
});
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.OnRejected = async (c, ct) =>
        await c.HttpContext.Response.WriteAsJsonAsync(new { detail = "Çok fazla deneme yaptınız. Bir dakika sonra tekrar deneyin." }, ct);
    o.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "-",
        _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = http.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimit:AuthPerMinute", 10),
        }));
});

// Yalnızca bir ters vekil (Nginx, Caddy) arkasındayken açılır; aksi hâlde istemci IP'si taklit edilebilir.
if (config.GetValue<bool>("BehindProxy"))
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
    });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<RichDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<Seeder>().RunAsync();
}

if (config.GetValue<bool>("BehindProxy")) app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (http, next) =>
{
    var h = http.Response.Headers;
    h.XContentTypeOptions = "nosniff";
    h.XFrameOptions = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h.ContentSecurityPolicy = "default-src 'self'; img-src 'self' https: data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await next();
});

var staticFiles = new StaticFileOptions
{
    // Vite dosya adına içerik özeti koyar; assets sonsuza dek önbelleklenebilir, index.html asla.
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl =
        c.Context.Request.Path.StartsWithSegments("/assets") ? "public,max-age=31536000,immutable" : "no-cache",
};
app.UseStaticFiles(staticFiles);
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapOpenApi();
app.MapHealthChecks("/health");
app.MapControllers();
app.Map("/api/{**rest}", () => Results.Problem(statusCode: 404, detail: "Böyle bir uç nokta yok."));
app.MapFallbackToFile("index.html", staticFiles);

app.Run();

public partial class Program;
