using StudioManagement.Models;

namespace StudioManagement.Services;

// Paket kullanımına ait ortak kurallar. PostgreSQL deposu aynı kuralı SQL ile uygular.
public static class PackageRules
{
    // Oturum tarihinde geçerli ve dersi kalan paketlerden bitişi en yakın olan seçilir.
    public static MemberPackage? ChooseUsable(IEnumerable<MemberPackage> packages, Func<int, int> usedCount, DateOnly date) =>
        packages.Where(x => x.StartDate <= date && date <= x.EndDate && usedCount(x.Id) < x.LessonCount)
            .OrderBy(x => x.EndDate).ThenBy(x => x.Id).FirstOrDefault();

    public static string Status(MemberPackage package, int used, DateOnly today) =>
        used >= package.LessonCount ? "completed"
        : today > package.EndDate ? "expired"
        : today < package.StartDate ? "upcoming"
        : "active";

    public static string InvoiceNumber(string prefix, int year, int sequence) => $"{prefix}-{year}-{sequence:D6}";
}
