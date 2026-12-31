using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Kart ödemesi isteğini PaymentService'e iletir. Kart numarası bu uca gönderilmez, yalnızca token gönderilir.
[ApiController]
[Route("api/payments")]
public class PaymentsController(PaymentService service) : ControllerBase
{
    [HttpPost("createPayment")]
    public ActionResult<PaymentResultDto> Create(PaymentRequest request)
    {
        var result = service.Pay(request);
        return CreatedAtAction(nameof(InvoicesController.GetById), "Invoices", new { id = result.Invoice.Id }, result);
    }
}
