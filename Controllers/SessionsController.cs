using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Programı listeler; oturum ekleme, güncelleme ve oturum katılımcısı isteklerini servislere iletir.
[ApiController]
[Route("api/sessions")]
public class SessionsController(SessionService service, BookingService bookings) : ControllerBase
{
    [HttpGet("getTodaySessions")]
    public ActionResult<IReadOnlyList<TodaySessionDto>> GetToday()
    {
        return Ok(service.GetToday());
    }

    [HttpGet("getSessions")]
    public ActionResult<IReadOnlyList<SessionDto>> GetSessions([FromQuery] DateOnly? date, [FromQuery] int? roomId)
        => Ok(service.GetSessions(date, roomId));

    [HttpGet("getSessionById/{id:int}")]
    public ActionResult<SessionDto> GetById(int id)
    {
        return Ok(service.GetById(id));
    }

    [HttpPost("createSession")]
    public ActionResult<SessionDto> Create(SessionRequest request)
    {
        var session = service.Create(request);
        // 201 yanıtının Location başlığı, yeni oturumun okunabileceği adresi gösterir.
        return CreatedAtAction(nameof(GetById), new { id = session.Id }, session);
    }

    [HttpPut("updateSession/{id:int}")]
    public ActionResult<SessionDto> Update(int id, SessionRequest request)
    {
        return Ok(service.Update(id, request));
    }

    // ?ids=1,2,3 → { "1": { booked, capacity }, ... }
    [HttpGet("getOccupancy")]
    public ActionResult<IReadOnlyDictionary<int, OccupancyDto>> GetOccupancy([FromQuery] string? ids) => Ok(bookings.GetOccupancy(ids));

    [HttpGet("getSessionBookings/{id:int}")]
    public ActionResult<SessionBookingsDto> GetBookings(int id) => Ok(bookings.GetSessionBookings(id));

    [HttpPost("createBooking/{id:int}")]
    public ActionResult<CreatedBookingDto> CreateBooking(int id, BookingRequest request)
    {
        var booking = bookings.Create(id, request);
        return CreatedAtAction(nameof(GetBookings), new { id }, booking);
    }

    // CORS yalnızca GET, POST ve PUT'a izin verdiği için iptal DELETE değil PUT'tur.
    [HttpPut("cancelBooking/{id:int}")]
    public ActionResult<BookingDto> CancelBooking(int id) => Ok(bookings.Cancel(id));
}
