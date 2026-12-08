using System.Security.Claims;
using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using FairPrice.Api.Models;
using FairPrice.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Controllers;

[ApiController]
[Route("api/listings")]
[Authorize(Roles = Roles.Farmer)]
public class ListingsController(FairPriceDbContext db, PriceProposalService proposals, ILogger<ListingsController> logger)
    : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Creates a listing and starts its price workflow. If the agent is down the listing
    /// is still saved, and the proposal can be requested again later.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ListingDto>> Create(CreateListingDto dto, CancellationToken ct)
    {
        if (!await db.Crops.AnyAsync(c => c.Id == dto.CropId, ct) ||
            !await db.Regions.AnyAsync(r => r.Id == dto.RegionId, ct))
            return NotFound(new { error = "Unknown crop or region." });

        var created = new Listing
        {
            Id = Guid.NewGuid(), FarmerId = UserId, CropId = dto.CropId!.Value, RegionId = dto.RegionId!.Value,
            Quantity = dto.Quantity, ClaimedGrade = dto.ClaimedGrade, MinPrice = dto.MinPrice,
            Description = dto.Description
        };
        db.Listings.Add(created);
        await db.SaveChangesAsync(ct);

        var listing = await proposals.Listings.FirstAsync(l => l.Id == created.Id, ct);
        try
        {
            await proposals.StartAsync(listing, ct);
        }
        catch (Exception ex) when (ex is AgentUnavailableException or AgentConflictException)
        {
            logger.LogWarning(ex, "Listing {ListingId} saved without a price proposal.", listing.Id);
        }

        return StatusCode(StatusCodes.Status201Created, PriceProposalService.ToDto(listing));
    }

    [HttpGet("mine")]
    public async Task<List<ListingDto>> Mine(CancellationToken ct)
    {
        var listings = await proposals.Listings
            .Where(l => l.FarmerId == UserId).OrderByDescending(l => l.CreatedAt).ToListAsync(ct);
        return [.. listings.Select(PriceProposalService.ToDto)];
    }
}
