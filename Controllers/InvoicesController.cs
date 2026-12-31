using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Faturaları (isteğe bağlı üye filtresiyle) ve tek bir faturayı döndürür.
[ApiController]
[Route("api/invoices")]
public class InvoicesController(InvoiceService service) : ControllerBase
{
    [HttpGet("getInvoices")]
    public ActionResult<IReadOnlyList<InvoiceDto>> GetInvoices([FromQuery] int? memberId) => Ok(service.GetInvoices(memberId));

    [HttpGet("getInvoiceById/{id:int}")]
    public ActionResult<InvoiceDto> GetById(int id) => Ok(service.GetById(id));
}
