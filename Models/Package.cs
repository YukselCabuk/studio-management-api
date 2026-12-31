namespace StudioManagement.Models;

// Satılabilecek ders paketinin tanımıdır; fiyat KDV dahildir.
public record Package(
    int Id,
    string Name,
    int LessonCount,
    decimal Price,
    int ValidityDays,
    bool Active);
