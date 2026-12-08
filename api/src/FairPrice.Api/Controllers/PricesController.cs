using System.ComponentModel.DataAnnotations;
using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using FairPrice.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FairPrice.Api.Controllers;

[ApiController]
[Route("api/prices")]
[Authorize]
public class PricesController(FairPriceDbContext db, AgentClient agent, TodayPriceCatalogService catalog) : ControllerBase
{
    /// <summary>GET /api/prices/today: fair-price estimates for the catalog crops.</summary>
    [HttpGet("today")]
    public Task<TodayPricesResponseDto> Today([FromQuery] string? region, [FromQuery] string? grade, CancellationToken ct) =>
        catalog.GetLivePrices(region, grade, ct);

    /// <summary>GET /api/prices/estimate: live estimate while a farmer fills in the crop form.</summary>
    [HttpGet("estimate")]
    public async Task<ActionResult<PriceEstimateResultDto>> Estimate(
        [FromQuery] Guid cropId,
        [FromQuery] Guid regionId,
        [FromQuery, Range(0.01, 1_000_000)] decimal quantity = 100m,
        [FromQuery, RegularExpression("^[ABC]$")] string grade = "A",
        CancellationToken ct = default)
    {
        var crop = await db.Crops.FindAsync([cropId], ct);
        var region = await db.Regions.FindAsync([regionId], ct);
        if (crop is null || region is null) return NotFound(new { error = "Unknown crop or region." });

        return await agent.EstimateFairPriceAsync(
            new ListingContext(crop.Id.ToString(), crop.Name, region.Id.ToString(), region.Name, quantity, grade), ct);
    }
}
