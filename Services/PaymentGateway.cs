using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace StudioManagement.Services;

// Kart tahsilatı yapan sağlayıcının sözleşmesi. Gerçek bir sağlayıcı (iyzico, PayTR, Stripe…) bu arayüzle eklenir;
// PaymentService değişmez. Kart numarası backend'e hiç gelmez, yalnızca sağlayıcının ürettiği tek kullanımlık token gelir.
public interface IPaymentGateway
{
    ChargeResult Charge(string cardToken, decimal amount);
}

public record ChargeResult(string Brand, string Last4, string AuthCode, bool IsDemo);

// DEMO sağlayıcı: para çekmez. Token biçimi "tok_demo_{marka}_{son4}"; "tok_demo_declined" her zaman reddedilir.
public partial class DemoPaymentGateway : IPaymentGateway
{
    private static readonly Dictionary<string, string> Brands = new()
    {
        ["visa"] = "Visa", ["mastercard"] = "Mastercard", ["amex"] = "American Express", ["troy"] = "Troy"
    };

    public ChargeResult Charge(string cardToken, decimal amount)
    {
        if (cardToken == "tok_demo_declined")
            throw new PaymentDeclinedException("Kart reddedildi (demo): yetersiz bakiye. Başka bir kart deneyin.");
        var match = DemoToken().Match(cardToken);
        if (!match.Success) throw new ValidationException("Kart token'ı geçersiz. Ödeme formunu yeniden doldurun.");
        var authCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
        return new ChargeResult(Brands[match.Groups[1].Value], match.Groups[2].Value, authCode, true);
    }

    [GeneratedRegex("^tok_demo_(visa|mastercard|amex|troy)_([0-9]{4})$")]
    private static partial Regex DemoToken();
}
