namespace StudioManagement.Models;

// Bir üyenin belirli bir oturuma katılım kaydıdır (rezervasyon).
// MemberPackageId doluysa katılım üyenin paketinden bir ders düşmüştür; boşsa paketsiz (tek ders) kayıttır.
public record Booking(
    int Id,
    int SessionId,
    int MemberId,
    int? MemberPackageId,
    DateTimeOffset CreatedAt);
