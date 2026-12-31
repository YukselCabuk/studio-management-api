namespace StudioManagement.Models;

// Ödemeden oluşan fatura ve kalemleri. Tutarlar KDV dahildir; matrah ve KDV toplamdan hesaplanır.
public record Invoice(
    int Id,
    string Number,
    DateTimeOffset IssuedAt,
    int MemberId,
    string MemberName,
    decimal Net,
    decimal Vat,
    decimal Total,
    decimal VatRate,
    int PaymentId,
    IReadOnlyList<InvoiceItem> Items);

// Kind: "package" veya "due". Ref: paket kimliği ya da aidat dönemi (yyyy-MM).
public record InvoiceItem(
    string Kind,
    string Ref,
    string Description,
    int Quantity,
    decimal UnitPrice);

// Ödeme, fatura ve (varsa) paket tanımı ile aidat işaretlemesinin tek işlemde kaydedilmesi için gereken bilgiler.
public record Sale(
    Member Member,
    InvoiceItem Item,
    decimal Net,
    decimal Vat,
    decimal Total,
    decimal VatRate,
    string InvoicePrefix,
    int InvoiceYear,
    Payment Payment,
    Package? Package,
    DateOnly? PackageStart,
    string? DuePeriod);

public record SaleResult(
    Invoice Invoice,
    Payment Payment,
    MemberPackage? MemberPackage);
