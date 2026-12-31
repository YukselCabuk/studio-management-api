using System.ComponentModel.DataAnnotations;
using System.Globalization;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Paket satışı veya aylık aidat için karttan ödeme alır; fatura, paket tanımı ve aidat işaretlemesini tek işlemde kaydeder.
public class PaymentService(
    IStudioRepository repository,
    MemberService members,
    MembershipFeeService fees,
    PackageService packages,
    IPaymentGateway gateway,
    StudioClock clock,
    IConfiguration configuration)
{
    public PaymentResultDto Pay(PaymentRequest request)
    {
        var member = members.GetRequiredMember(request.MemberId);
        var holder = request.Holder?.Trim() ?? "";
        if (holder.Length < 3 || holder.Length > 60) throw new ValidationException("Kart üzerindeki ad 3-60 karakter olmalıdır.");
        var (item, package, period) = Resolve(member, request.Item ?? throw new ValidationException("Ödeme kalemi zorunludur."));
        if (item.UnitPrice <= 0) throw new ValidationException("Ödenecek tutar 0 ₺ olamaz.");

        var rate = configuration.GetValue("Studio:VatRate", 20m);
        var total = item.UnitPrice * item.Quantity;
        var (net, vat) = InvoiceService.VatBreakdown(total, rate);

        // Tahsilat kayıttan önce yapılır. Gerçek bir sağlayıcıda RecordSale başarısız olursa tahsilat iptal (void/refund) edilmelidir.
        var charge = gateway.Charge(request.CardToken, total);
        var payment = new Payment(0, member.Id, total, charge.Brand, charge.Last4,
            holder.ToUpper(CultureInfo.GetCultureInfo("tr-TR")), charge.AuthCode, charge.IsDemo, DateTimeOffset.UtcNow);
        var sale = new Sale(member, item, net, vat, total, rate, configuration["Studio:InvoicePrefix"] ?? "STD",
            clock.Today.Year, payment, package, package is null ? null : clock.Today, period);
        var result = repository.RecordSale(sale);
        return new PaymentResultDto(InvoiceService.ToDto(result.Invoice, result.Payment), InvoiceService.ToDto(result.Payment),
            result.MemberPackage is null ? null : packages.ToDto(result.MemberPackage, member.Name));
    }

    private (InvoiceItem Item, Package? Package, string? Period) Resolve(Member member, PaymentItemRequest item)
    {
        switch (item.Kind)
        {
            case "package":
                var package = repository.GetPackage(item.PackageId ?? 0);
                if (package is null || !package.Active) throw new KeyNotFoundException("Seçilen paket satışta değil.");
                return (new InvoiceItem("package", package.Id.ToString(CultureInfo.InvariantCulture),
                    $"{package.Name} ({package.LessonCount} ders · {package.ValidityDays} gün geçerli)", 1, package.Price), package, null);
            case "due":
                var period = item.Period ?? throw new ValidationException("Aidat dönemi zorunludur (yyyy-MM).");
                var due = fees.GetDue(member.Id, period);
                if (due.IsRecorded && due.IsPaid) throw new ConflictException($"{period} dönemi aidatı zaten ödenmiş.");
                return (new InvoiceItem("due", period, $"Aylık aidat · {period} dönemi", 1, due.Amount), null, period);
            default:
                throw new ValidationException("Ödeme kalemi türü package veya due olmalıdır.");
        }
    }
}
