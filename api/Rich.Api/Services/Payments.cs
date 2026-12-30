namespace Rich.Api.Services;

public record PaymentResult(bool Success, string? Reference, string? Error);

/// <summary>
/// Ödeme kuruluşu sözleşmesi. Gerçek bir sağlayıcıya (iyzico, PayTR, Stripe) geçerken yalnızca
/// bu arayüzün yeni bir uygulaması yazılır; sipariş akışı değişmez.
/// </summary>
public interface IPaymentProvider
{
    Task<PaymentResult> ChargeAsync(string token, decimal amount, string orderNumber, CancellationToken ct);
    Task RefundAsync(string reference, decimal amount, CancellationToken ct);
}

/// <summary>
/// Para çekmeyen test sağlayıcısı. Kart numarası sunucuya hiç gelmez: tarayıcı, test kartını
/// bir belirtece çevirir (gerçek sağlayıcıların istemci kitaplıklarının yaptığı gibi).
/// </summary>
public class DemoPaymentProvider(ILogger<DemoPaymentProvider> log) : IPaymentProvider
{
    public Task<PaymentResult> ChargeAsync(string token, decimal amount, string orderNumber, CancellationToken ct)
    {
        var result = token switch
        {
            "tok_test_success" => new PaymentResult(true, $"demo_{Guid.NewGuid():N}", null),
            "tok_test_insufficient" => new PaymentResult(false, null, "Kart limiti yetersiz. Başka bir kart deneyin."),
            _ => new PaymentResult(false, null, "Kart banka tarafından reddedildi."),
        };
        log.LogInformation("Demo ödeme {Order}: {Amount} TL, başarılı={Success}", orderNumber, amount, result.Success);
        return Task.FromResult(result);
    }

    public Task RefundAsync(string reference, decimal amount, CancellationToken ct)
    {
        log.LogInformation("Demo iade {Reference}: {Amount} TL", reference, amount);
        return Task.CompletedTask;
    }
}
