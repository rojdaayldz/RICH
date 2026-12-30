using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Rich.Api.Services;

/// <summary>Kullanıcıya gösterilebilir iş kuralı hatası; ProblemDetails olarak döner.</summary>
public class ApiException(int status, string message, string? code = null) : Exception(message)
{
    public int Status { get; } = status;
    public string? Code { get; } = code;

    public static ApiException NotFound(string message) => new(404, message);
    public static ApiException Conflict(string message, string? code = null) => new(409, message, code);
    public static ApiException Invalid(string message) => new(400, message);
}

public class ApiExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not ApiException e) return false;
        http.Response.StatusCode = e.Status;
        var details = new ProblemDetails { Status = e.Status, Detail = e.Message };
        if (e.Code is not null) details.Extensions["code"] = e.Code;
        return await problems.TryWriteAsync(new() { HttpContext = http, ProblemDetails = details });
    }
}

public static class ClaimsExtensions
{
    public static int? UserIdOrNull(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue("sub"), out var id) ? id : null;

    public static int UserId(this ClaimsPrincipal user) =>
        user.UserIdOrNull() ?? throw new ApiException(401, "Oturum açmanız gerekiyor.");
}

public static class TurkishText
{
    /// <summary>"Gömlek", "GÖMLEK" ve "gomlek" aynı metne iner: arama Türkçe klavye gerektirmez.</summary>
    public static string Fold(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            sb.Append(c switch
            {
                'ç' or 'Ç' => 'c',
                'ğ' or 'Ğ' => 'g',
                'ı' or 'I' or 'İ' => 'i',
                'ö' or 'Ö' => 'o',
                'ş' or 'Ş' => 's',
                'ü' or 'Ü' => 'u',
                _ => char.ToLowerInvariant(c),
            });
        }
        return sb.ToString();
    }

    public static string Slug(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in Fold(text))
        {
            if (char.IsAsciiLetterOrDigit(c)) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        return sb.ToString().Trim('-');
    }
}
