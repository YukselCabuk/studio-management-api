using System.ComponentModel.DataAnnotations;

namespace StudioManagement.DTOs;

// Kapasite, katılımcı, paket, ödeme ve fatura uçlarının JSON alanlarını tanımlar.

// Salon kapasitesi
public record RoomCapacityDto(int RoomId, int Capacity);

public class RoomCapacityRequest
{
    [Required(ErrorMessage = "Kapasite zorunludur.")]
    [Range(1, 200, ErrorMessage = "Kapasite 1 ile 200 arasında olmalıdır.")]
    public int? Capacity { get; set; }
}

// Katılımcılar (rezervasyon)
public record OccupancyDto(int Booked, int Capacity);

public record BookingDto(
    int Id,
    int SessionId,
    DateOnly SessionDate,
    int MemberId,
    string MemberName,
    int? MemberPackageId,
    string? PackageName,
    DateTimeOffset CreatedAt);

public record SessionBookingsDto(int SessionId, int Capacity, IReadOnlyList<BookingDto> Bookings);

// Remaining: paketten ders düştüyse paketin kalan ders sayısı, paketsiz kayıtta null.
public record CreatedBookingDto(
    int Id,
    int SessionId,
    DateOnly SessionDate,
    int MemberId,
    string MemberName,
    int? MemberPackageId,
    string? PackageName,
    int? Remaining,
    DateTimeOffset CreatedAt);

public class BookingRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir üye kimliği girin.")]
    public int MemberId { get; set; }
}

// Paketler
public record PackageDto(int Id, string Name, int LessonCount, decimal Price, int ValidityDays, bool Active);

public class PackageRequest
{
    [Required(ErrorMessage = "Paket adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Paket adı 2-100 karakter olmalıdır.")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Ders sayısı zorunludur.")]
    [Range(1, 500, ErrorMessage = "Ders sayısı 1 ile 500 arasında olmalıdır.")]
    public int? LessonCount { get; set; }

    [Required(ErrorMessage = "Fiyat zorunludur.")]
    public decimal? Price { get; set; }

    [Required(ErrorMessage = "Geçerlilik süresi zorunludur.")]
    [Range(1, 730, ErrorMessage = "Geçerlilik süresi 1 ile 730 gün arasında olmalıdır.")]
    public int? ValidityDays { get; set; }

    public bool Active { get; set; } = true;
}

// Status: active · completed (dersler bitti) · expired (süresi doldu) · upcoming (başlamadı)
public record MemberPackageDto(
    int Id,
    int MemberId,
    string MemberName,
    int PackageId,
    string Name,
    int LessonCount,
    decimal Price,
    DateOnly StartDate,
    DateOnly EndDate,
    int? InvoiceId,
    DateTimeOffset CreatedAt,
    int Used,
    int Remaining,
    string Status);

// Geçerli paket yoksa Package null döner (boş 204 yanıtı yerine her zaman JSON).
public record UsablePackageDto(MemberPackageDto? Package);

// Ödeme ve fatura
public class PaymentItemRequest
{
    [Required(ErrorMessage = "Ödeme kalemi türü zorunludur (package veya due).")]
    public string Kind { get; set; } = "";
    public int? PackageId { get; set; }
    public string? Period { get; set; }
}

// Kart numarası bu isteğe hiç girmez. Ödeme formu (gerçekte ödeme sağlayıcısının formu) kartı
// tek kullanımlık bir "token"a çevirir; backend yalnızca bu token ile tahsilat ister.
public class PaymentRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir üye kimliği girin.")]
    public int MemberId { get; set; }

    [Required(ErrorMessage = "Ödeme kalemi zorunludur.")]
    public PaymentItemRequest? Item { get; set; }

    [Required(ErrorMessage = "Kart token'ı zorunludur.")]
    [StringLength(100, ErrorMessage = "Kart token'ı geçersiz.")]
    public string CardToken { get; set; } = "";

    [Required(ErrorMessage = "Kart üzerindeki ad zorunludur.")]
    [StringLength(60, MinimumLength = 3, ErrorMessage = "Kart üzerindeki ad 3-60 karakter olmalıdır.")]
    public string Holder { get; set; } = "";
}

public record PaymentDto(
    int Id,
    string Method,
    string Brand,
    string Last4,
    string Holder,
    string AuthCode,
    decimal Amount,
    bool Demo,
    DateTimeOffset CreatedAt);

public record InvoiceItemDto(string Kind, string Ref, string Description, int Quantity, decimal UnitPrice);

public record InvoiceDto(
    int Id,
    string Number,
    DateTimeOffset IssuedAt,
    int MemberId,
    string MemberName,
    IReadOnlyList<InvoiceItemDto> Items,
    decimal Net,
    decimal Vat,
    decimal Total,
    decimal Rate,
    PaymentDto Payment);

public record PaymentResultDto(InvoiceDto Invoice, PaymentDto Payment, MemberPackageDto? MemberPackage);
