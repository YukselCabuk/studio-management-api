namespace StudioManagement.DTOs;

// Storage: "postgres" veya "memory". Database: "connected" (bağlı), "unavailable" (ulaşılamıyor), "none" (bellek modu, veritabanı yok).
// Bağlantı adresi, kullanıcı adı gibi ayrıntılar bilerek döndürülmez.
public record StatusDto(
    string Storage,
    bool Persistent,
    string Database,
    int? LatencyMs,
    DateTimeOffset CheckedAt);
