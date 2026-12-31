namespace StudioManagement.Models;

// Oturumların bağlandığı salonun kimliğini, adını ve bir oturuma katılabilecek en fazla kişi sayısını taşır.
public record Room(
    int Id,
    string Name,
    int Capacity = 10);
