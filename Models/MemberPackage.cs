namespace StudioManagement.Models;

// Üyenin satın aldığı paket. Ad, ders sayısı ve fiyat satış anındaki hâliyle kopyalanır;
// paket tanımı sonradan değişse de eski satışlar etkilenmez. Kullanılan ders sayısı rezervasyonlardan hesaplanır.
public record MemberPackage(
    int Id,
    int MemberId,
    int PackageId,
    string Name,
    int LessonCount,
    decimal Price,
    DateOnly StartDate,
    DateOnly EndDate,
    int? InvoiceId,
    DateTimeOffset CreatedAt);
