using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Faturaları listeler ve ödeme bilgisiyle birlikte DTO'ya çevirir; KDV dökümünü hesaplar.
public class InvoiceService(IStudioRepository repository, MemberService members)
{
    public IReadOnlyList<InvoiceDto> GetInvoices(int? memberId)
    {
        if (memberId.HasValue) members.GetRequiredMember(memberId.Value);
        return repository.GetInvoices(memberId).Select(ToDto).ToArray();
    }

    public InvoiceDto GetById(int id) => ToDto(repository.GetInvoice(id) ?? throw new KeyNotFoundException("Fatura bulunamadı."));

    internal InvoiceDto ToDto(Invoice invoice) =>
        ToDto(invoice, repository.GetPayment(invoice.PaymentId) ?? throw new KeyNotFoundException("Faturanın ödeme kaydı bulunamadı."));

    internal static InvoiceDto ToDto(Invoice invoice, Payment payment) => new(
        invoice.Id, invoice.Number, invoice.IssuedAt, invoice.MemberId, invoice.MemberName,
        invoice.Items.Select(x => new InvoiceItemDto(x.Kind, x.Ref, x.Description, x.Quantity, x.UnitPrice)).ToArray(),
        invoice.Net, invoice.Vat, invoice.Total, invoice.VatRate, ToDto(payment));

    internal static PaymentDto ToDto(Payment payment) => new(payment.Id, "card", payment.Brand, payment.Last4,
        payment.Holder, payment.AuthCode, payment.Amount, payment.IsDemo, payment.CreatedAt);

    // Fiyatlar KDV dahildir; matrah ve KDV toplamdan geriye doğru hesaplanır.
    public static (decimal Net, decimal Vat) VatBreakdown(decimal total, decimal rate)
    {
        var net = decimal.Round(total / (1 + rate / 100), 2, MidpointRounding.AwayFromZero);
        return (net, total - net);
    }
}
