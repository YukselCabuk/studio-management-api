using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Salonları listeler; salonların oturum başına kapasitesini okur ve günceller.
[ApiController]
[Route("api/rooms")]
public class RoomsController(RoomService service) : ControllerBase
{
    [HttpGet("getRooms")]
    public ActionResult<IReadOnlyList<LookupDto>> GetRooms()
    {
        return Ok(service.GetRooms());
    }

    [HttpGet("getRoomCapacities")]
    public ActionResult<IReadOnlyDictionary<int, int>> GetCapacities() => Ok(service.GetCapacities());

    [HttpPut("updateRoomCapacity/{id:int}")]
    public ActionResult<RoomCapacityDto> UpdateCapacity(int id, RoomCapacityRequest request) => Ok(service.UpdateCapacity(id, request));
}
