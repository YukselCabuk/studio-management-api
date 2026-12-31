using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Models;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Oturum doluluğunu hesaplar; oturuma üye ekler veya çıkarır. Paketten ders düşme kuralı repository'deki tek işlemdedir.
public class BookingService(IStudioRepository repository, MemberService members)
{
    public IReadOnlyDictionary<int, OccupancyDto> GetOccupancy(string? ids)
    {
        var sessionIds = ParseIds(ids);
        var capacities = repository.GetRooms().ToDictionary(x => x.Id, x => x.Capacity);
        var counts = repository.GetBookings(sessionIds).GroupBy(x => x.SessionId).ToDictionary(x => x.Key, x => x.Count());
        var result = new Dictionary<int, OccupancyDto>();
        foreach (var id in sessionIds)
            if (repository.GetSession(id) is Session session)
                result[id] = new OccupancyDto(counts.GetValueOrDefault(id), capacities[session.RoomId]);
        return result;
    }

    public SessionBookingsDto GetSessionBookings(int sessionId)
    {
        var session = repository.GetSession(sessionId) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
        var capacity = repository.GetRooms().Single(x => x.Id == session.RoomId).Capacity;
        var bookings = repository.GetBookings([sessionId]);
        var packageNames = PackageNames(bookings);
        var names = repository.GetMembers().ToDictionary(x => x.Id, x => x.Name);
        return new SessionBookingsDto(sessionId, capacity, bookings.Select(x => ToDto(x, session, names, packageNames)).ToArray());
    }

    public CreatedBookingDto Create(int sessionId, BookingRequest request)
    {
        var session = repository.GetSession(sessionId) ?? throw new KeyNotFoundException("Oturum bulunamadı.");
        var member = members.GetRequiredMember(request.MemberId);
        var booking = repository.AddBooking(sessionId, member.Id);
        string? packageName = null;
        int? remaining = null;
        if (booking.MemberPackageId is int packageId)
        {
            var package = repository.GetMemberPackagesByIds([packageId]).Single();
            packageName = package.Name;
            remaining = package.LessonCount - repository.GetBookingsForPackages([packageId]).Count;
        }
        return new CreatedBookingDto(booking.Id, sessionId, session.Date, member.Id, member.Name,
            booking.MemberPackageId, packageName, remaining, booking.CreatedAt);
    }

    public BookingDto Cancel(int bookingId)
    {
        var booking = repository.CancelBooking(bookingId);
        var session = repository.GetSession(booking.SessionId)!;
        var names = repository.GetMembers().ToDictionary(x => x.Id, x => x.Name);
        return ToDto(booking, session, names, PackageNames([booking]));
    }

    private Dictionary<int, string> PackageNames(IReadOnlyList<Booking> bookings)
    {
        var ids = bookings.Where(x => x.MemberPackageId.HasValue).Select(x => x.MemberPackageId!.Value).Distinct().ToArray();
        return ids.Length == 0 ? [] : repository.GetMemberPackagesByIds(ids).ToDictionary(x => x.Id, x => x.Name);
    }

    private static BookingDto ToDto(Booking booking, Session session, Dictionary<int, string> names, Dictionary<int, string> packageNames) =>
        new(booking.Id, booking.SessionId, session.Date, booking.MemberId, names.GetValueOrDefault(booking.MemberId, "Silinmiş üye"),
            booking.MemberPackageId, booking.MemberPackageId is int id ? packageNames.GetValueOrDefault(id) : null, booking.CreatedAt);

    // "1,2,3" → [1, 2, 3]. En fazla 200 oturum sorulabilir.
    private static int[] ParseIds(string? ids)
    {
        if (string.IsNullOrWhiteSpace(ids)) return [];
        var parts = ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length > 200) throw new ValidationException("Tek istekte en fazla 200 oturum sorulabilir.");
        var result = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], out result[i]) || result[i] <= 0)
                throw new ValidationException("ids yalnızca virgülle ayrılmış pozitif oturum kimlikleri içermelidir; örnek: 1,2,3.");
        return result.Distinct().ToArray();
    }
}
