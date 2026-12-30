using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Rich.Api.Data;
using Rich.Api.Domain;

namespace Rich.Api.Services;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "rich";
    public int AccessMinutes { get; set; } = 15;
    public int RefreshDays { get; set; } = 14;

    public SymmetricSecurityKey SigningKey() => new(Encoding.UTF8.GetBytes(Key));
}

public record TokenPair(string Access, DateTime AccessExpires, string Refresh, DateTime RefreshExpires);

public class AuthService(RichDbContext db, IPasswordHasher<User> hasher, JwtOptions jwt)
{
    // Paralel sekmeler aynı anda yenileme isterse ikincisi "çalıntı belirteç" sayılmasın.
    private static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(30);

    // Kayıtlı olmayan e-postada da aynı süre harcanır; yanıt süresinden üyelik anlaşılmaz.
    private static readonly string DummyHash =
        new PasswordHasher<User>().HashPassword(null!, Guid.NewGuid().ToString());

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public async Task<User> RegisterAsync(string fullName, string email, string password, CancellationToken ct)
    {
        var user = new User { FullName = fullName.Trim(), Email = NormalizeEmail(email) };
        if (await db.Users.AnyAsync(x => x.Email == user.Email, ct))
            throw ApiException.Conflict("Bu e-posta adresiyle bir hesap zaten var.");
        user.PasswordHash = hasher.HashPassword(user, password);
        db.Users.Add(user);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw ApiException.Conflict("Bu e-posta adresiyle bir hesap zaten var."); }
        return user;
    }

    public async Task<User> LoginAsync(string email, string password, CancellationToken ct)
    {
        var normalized = NormalizeEmail(email);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Email == normalized, ct);
        if (!Verify(user, password) || user is null)
            throw new ApiException(401, "E-posta ya da şifre hatalı.");
        return user;
    }

    public bool Verify(User? user, string password) =>
        hasher.VerifyHashedPassword(user!, user?.PasswordHash ?? DummyHash, password)
            != PasswordVerificationResult.Failed;

    public async Task ChangePasswordAsync(User user, string current, string next, CancellationToken ct)
    {
        if (!Verify(user, current)) throw ApiException.Invalid("Mevcut şifre hatalı.");
        user.PasswordHash = hasher.HashPassword(user, next);
        await db.SaveChangesAsync(ct);
        await RevokeAllAsync(user.Id, ct);
    }

    public async Task<TokenPair> IssueAsync(User user, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var accessExpires = now.AddMinutes(jwt.AccessMinutes);
        var access = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Issuer,
            claims: [new Claim("sub", user.Id.ToString()), new Claim("role", user.Role.ToString())],
            expires: accessExpires,
            signingCredentials: new SigningCredentials(jwt.SigningKey(), SecurityAlgorithms.HmacSha256)));

        var refresh = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var refreshExpires = now.AddDays(jwt.RefreshDays);
        db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = Hash(refresh), ExpiresAt = refreshExpires });
        await db.RefreshTokens.Where(x => x.UserId == user.Id && x.ExpiresAt < now).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        return new TokenPair(access, accessExpires, refresh, refreshExpires);
    }

    /// <summary>
    /// Yenileme belirteci tek kullanımlıktır. Kullanılmış bir belirteç yeniden gelirse
    /// kopyalanmış kabul edilir ve kullanıcının bütün oturumları kapatılır.
    /// </summary>
    public async Task<(User User, TokenPair Tokens)?> RefreshAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var now = DateTime.UtcNow;
        var stored = await db.RefreshTokens.Include(x => x.User).SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (stored is null || stored.ExpiresAt < now) return null;
        if (stored.RevokedAt is { } revoked && now - revoked > RotationGrace)
        {
            await RevokeAllAsync(stored.UserId, ct);
            return null;
        }
        stored.RevokedAt ??= now;
        return (stored.User, await IssueAsync(stored.User, ct));
    }

    /// <summary>Çıkışta kayıt silinir; iptal edilmiş belirteç tolerans süresinden de yararlanamaz.</summary>
    public Task LogoutAsync(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        return db.RefreshTokens.Where(x => x.TokenHash == hash).ExecuteDeleteAsync(ct);
    }

    public Task RevokeAllAsync(int userId, CancellationToken ct) =>
        db.RefreshTokens.Where(x => x.UserId == userId).ExecuteDeleteAsync(ct);

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
