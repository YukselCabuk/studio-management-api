using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Arayüzdeki "veritabanına bağlı / bağlı değil" göstergesi için depolama durumunu döndürür.
// Veritabanına ulaşılamasa da 200 döner; durum yanıtın içindeki database alanındadır.
[ApiController]
[Route("api/health")]
public class HealthController(StatusService service) : ControllerBase
{
    [HttpGet("getStatus")]
    public async Task<ActionResult<StatusDto>> GetStatus(CancellationToken cancellationToken)
        => Ok(await service.GetStatusAsync(cancellationToken));
}
