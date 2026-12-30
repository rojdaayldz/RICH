using Npgsql;

namespace Rich.Api.Data;

public static class ConnectionStrings
{
    /// <summary>Barındırma hizmetleri postgres://kullanici:parola@sunucu/db verir; Npgsql bunu doğrudan okuyamaz.</summary>
    public static string Normalize(string value)
    {
        if (!value.StartsWith("postgres://") && !value.StartsWith("postgresql://")) return value;
        var uri = new Uri(value);
        var user = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(user[0]),
            Password = user.Length > 1 ? Uri.UnescapeDataString(user[1]) : null,
            // Sunucusuz ortamda çok sayıda kopya açılabilir; her biri az bağlantı tutar.
            MaxPoolSize = 5,
        };
        if (uri.Query.Contains("sslmode=require")) builder.SslMode = SslMode.Require;
        if (uri.Query.Contains("sslmode=verify-full")) builder.SslMode = SslMode.VerifyFull;
        return builder.ConnectionString;
    }
}
