using System.ComponentModel.DataAnnotations;
using StudioManagement.DTOs;
using StudioManagement.Repositories;

namespace StudioManagement.Services;

// Salon listesini ve salonların oturum başına kapasitesini yönetir.
public class RoomService(IStudioRepository repository)
{
    public IReadOnlyList<LookupDto> GetRooms()
    {
        return repository.GetRooms()
            .Select(x => new LookupDto(x.Id, x.Name))
            .ToArray();
    }

    // Anahtar salon kimliğidir: { "1": 10, "2": 8 }
    public IReadOnlyDictionary<int, int> GetCapacities() => repository.GetRooms().ToDictionary(x => x.Id, x => x.Capacity);

    public RoomCapacityDto UpdateCapacity(int roomId, RoomCapacityRequest request)
    {
        if (!repository.GetRooms().Any(x => x.Id == roomId)) throw new KeyNotFoundException("Salon bulunamadı.");
        var capacity = request.Capacity ?? throw new ValidationException("Kapasite zorunludur.");
        if (capacity < 1 || capacity > 200) throw new ValidationException("Kapasite 1 ile 200 arasında olmalıdır.");
        repository.UpdateRoomCapacity(roomId, capacity);
        return new RoomCapacityDto(roomId, capacity);
    }
}
