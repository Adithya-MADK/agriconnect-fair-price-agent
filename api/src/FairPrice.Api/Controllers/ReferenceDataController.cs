using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Controllers;

[ApiController]
[Route("api/reference")]
[Authorize]
public class ReferenceDataController(FairPriceDbContext db) : ControllerBase
{
    [HttpGet("crops")]
    public Task<List<ReferenceItemDto>> Crops() =>
        db.Crops.OrderBy(c => c.Name).Select(c => new ReferenceItemDto(c.Id, c.Name)).ToListAsync();

    [HttpGet("regions")]
    public Task<List<ReferenceItemDto>> Regions() =>
        db.Regions.OrderBy(r => r.Name).Select(r => new ReferenceItemDto(r.Id, r.Name)).ToListAsync();
}
