using Microsoft.AspNetCore.Mvc;
using StudioManagement.DTOs;
using StudioManagement.Services;

namespace StudioManagement.Controllers;

// Satılabilecek ders paketlerinin tanımlarını listeler, ekler ve günceller.
[ApiController]
[Route("api/packages")]
public class PackagesController(PackageService service) : ControllerBase
{
    [HttpGet("getPackages")]
    public ActionResult<IReadOnlyList<PackageDto>> GetPackages() => Ok(service.GetPackages());

    [HttpPost("createPackage")]
    public ActionResult<PackageDto> Create(PackageRequest request)
    {
        var package = service.Create(request);
        return CreatedAtAction(nameof(GetPackages), null, package);
    }

    [HttpPut("updatePackage/{id:int}")]
    public ActionResult<PackageDto> Update(int id, PackageRequest request) => Ok(service.Update(id, request));
}
