using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rich.Api.Data;
using Rich.Api.Domain;
using Rich.Api.Services;

namespace Rich.Api.Controllers;

public record ProfileRequest(
    [Required(ErrorMessage = "Ad soyad gerekli."), StringLength(100, MinimumLength = 3, ErrorMessage = "Ad soyad en az 3 karakter olmalı.")] string FullName,
    [RegularExpression(@"^0?5\d{9}$", ErrorMessage = "Telefonu 05XXXXXXXXX biçiminde girin.")] string? Phone);

public record PasswordRequest(
    [Required] string Current,
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "Yeni şifre en az 8 karakter olmalı.")] string Next);

public record DeleteAccountRequest([Required] string Password);

public record AddressDto(int Id, string Title, string FullName, string Phone, string City, string District, string Line);

public record AddressRequest(
    [Required(ErrorMessage = "Adres başlığı gerekli."), StringLength(40)] string Title, [Required] AddressFields Address);

[ApiController, Route("api/account"), Authorize]
public class AccountController(RichDbContext db, AuthService auth) : ControllerBase
{
    [HttpPut("profile")]
    public async Task<UserDto> UpdateProfile(ProfileRequest r, CancellationToken ct)
    {
        var user = await MeAsync(ct);
        user.FullName = r.FullName.Trim();
        user.Phone = r.Phone;
        await db.SaveChangesAsync(ct);
        return UserDto.From(user);
    }

    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(PasswordRequest r, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(await MeAsync(ct), r.Current, r.Next, ct);
        return NoContent();
    }

    /// <summary>Hesap, adres, favori ve yorumlar silinir; siparişler muhasebe için kullanıcısız kalır.</summary>
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(DeleteAccountRequest r, CancellationToken ct)
    {
        var user = await MeAsync(ct);
        if (user.Role == UserRole.Admin) throw ApiException.Invalid("Yönetici hesabı buradan silinemez.");
        if (!auth.Verify(user, r.Password)) throw ApiException.Invalid("Şifre hatalı.");
        db.Users.Remove(user);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("addresses")]
    public Task<List<AddressDto>> Addresses(CancellationToken ct)
    {
        var userId = User.UserId();
        return db.Addresses.Where(x => x.UserId == userId).OrderBy(x => x.Id)
            .Select(x => new AddressDto(x.Id, x.Title, x.FullName, x.Phone, x.City, x.District, x.Line)).ToListAsync(ct);
    }

    [HttpPost("addresses")]
    public async Task<IActionResult> AddAddress(AddressRequest r, CancellationToken ct)
    {
        var userId = User.UserId();
        if (await db.Addresses.CountAsync(x => x.UserId == userId, ct) >= 10)
            throw ApiException.Invalid("En fazla 10 adres kaydedebilirsiniz.");
        var a = r.Address;
        db.Addresses.Add(new Address
        {
            UserId = userId, Title = r.Title.Trim(), FullName = a.FullName.Trim(), Phone = a.Phone,
            City = a.City.Trim(), District = a.District.Trim(), Line = a.Line.Trim(),
        });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("addresses/{id:int}")]
    public async Task<IActionResult> DeleteAddress(int id, CancellationToken ct)
    {
        var userId = User.UserId();
        await db.Addresses.Where(x => x.Id == id && x.UserId == userId).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    [HttpGet("favorites")]
    public Task<List<ProductCard>> Favorites(CancellationToken ct)
    {
        var userId = User.UserId();
        return db.Favorites.Where(x => x.UserId == userId && x.Product.IsActive).OrderByDescending(x => x.CreatedAt)
            .Select(x => x.Product).Select(ProductCard.From).ToListAsync(ct);
    }

    [HttpPut("favorites/{productId:int}")]
    public async Task<IActionResult> AddFavorite(int productId, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(x => x.Id == productId && x.IsActive, ct)) throw ApiException.NotFound("Ürün bulunamadı.");
        await db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "Favorites" ("UserId", "ProductId", "CreatedAt") VALUES ({User.UserId()}, {productId}, now()) ON CONFLICT DO NOTHING""", ct);
        return NoContent();
    }

    [HttpDelete("favorites/{productId:int}")]
    public async Task<IActionResult> RemoveFavorite(int productId, CancellationToken ct)
    {
        var userId = User.UserId();
        await db.Favorites.Where(x => x.UserId == userId && x.ProductId == productId).ExecuteDeleteAsync(ct);
        return NoContent();
    }

    private async Task<User> MeAsync(CancellationToken ct) =>
        await db.Users.FindAsync([User.UserId()], ct) ?? throw new ApiException(401, "Oturum açmanız gerekiyor.");
}
