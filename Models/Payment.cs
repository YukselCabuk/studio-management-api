namespace StudioManagement.Models;

// Onaylanmış kart ödemesi. Kart numarası ve güvenlik kodu hiçbir zaman saklanmaz; yalnızca marka ve son 4 hane tutulur.
public record Payment(
    int Id,
    int MemberId,
    decimal Amount,
    string Brand,
    string Last4,
    string Holder,
    string AuthCode,
    bool IsDemo,
    DateTimeOffset CreatedAt);
