using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Controllers;

public record RegisterRequest(
    [Required(ErrorMessage = "Ad soyad gerekli."), StringLength(100, MinimumLength = 3, ErrorMessage = "Ad soyad en az 3 karakter olmalı.")] string FullName,
    [Required(ErrorMessage = "E-posta gerekli."), EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), StringLength(200)] string Email,
    [Required(ErrorMessage = "Şifre gerekli."), StringLength(100, MinimumLength = 8, ErrorMessage = "Şifre en az 8 karakter olmalı.")] string Password);

public record LoginRequest([Required] string Email, [Required] string Password);

public record UserDto(int Id, string FullName, string Email, string? Phone, UserRole Role)
{
    public static UserDto From(User u) => new(u.Id, u.FullName, u.Email, u.Phone, u.Role);
}

[ApiController, Route("api/auth")]
public class AuthController(AuthService auth, RichDbContext db) : ControllerBase
{
    public const string AccessCookie = "rich_access";
    public const string RefreshCookie = "rich_refresh";

    [HttpPost("register"), EnableRateLimiting("auth")]
    public async Task<UserDto> Register(RegisterRequest r, CancellationToken ct)
    {
        var user = await auth.RegisterAsync(r.FullName, r.Email, r.Password, ct);
        SetCookies(await auth.IssueAsync(user, ct));
        return UserDto.From(user);
    }

    [HttpPost("login"), EnableRateLimiting("auth")]
    public async Task<UserDto> Login(LoginRequest r, CancellationToken ct)
    {
        var user = await auth.LoginAsync(r.Email, r.Password, ct);
        SetCookies(await auth.IssueAsync(user, ct));
        return UserDto.From(user);
    }

    [HttpPost("refresh")]
    public async Task<ActionResult<UserDto>> Refresh(CancellationToken ct)
    {
        if (Request.Cookies[RefreshCookie] is not { } token || await auth.RefreshAsync(token, ct) is not { } result)
        {
            ClearCookies();
            return Problem(statusCode: 401, detail: "Oturumunuz sona erdi.");
        }
        SetCookies(result.Tokens);
        return UserDto.From(result.User);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (Request.Cookies[RefreshCookie] is { } token) await auth.LogoutAsync(token, ct);
        ClearCookies();
        return NoContent();
    }

    /// <summary>Oturum yoksa 204 döner; ziyaretçi için hata değildir.</summary>
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        if (User.UserIdOrNull() is not { } id)
            return Request.Cookies.ContainsKey(RefreshCookie) ? Problem(statusCode: 401) : NoContent();
        var user = await db.Users.FindAsync([id], ct);
        return user is null ? NoContent() : UserDto.From(user);
    }

    // JWT, JavaScript'in okuyamadığı HttpOnly çerezde durur (XSS ile çalınamaz);
    // SameSite=Strict başka sitelerden istek atılmasını (CSRF) engeller.
    private void SetCookies(TokenPair t)
    {
        Response.Cookies.Append(AccessCookie, t.Access, Options("/api", t.AccessExpires));
        Response.Cookies.Append(RefreshCookie, t.Refresh, Options("/api/auth", t.RefreshExpires));
    }

    private void ClearCookies()
    {
        Response.Cookies.Delete(AccessCookie, Options("/api", null));
        Response.Cookies.Delete(RefreshCookie, Options("/api/auth", null));
    }

    private CookieOptions Options(string path, DateTime? expires) => new()
    {
        HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, Path = path, Expires = expires,
    };
}
