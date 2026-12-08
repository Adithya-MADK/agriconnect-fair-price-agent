using System.Security.Claims;
using FairPrice.Api.Dtos;
using FairPrice.Api.Models;
using FairPrice.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Controllers;

[ApiController]
[Route("api/price-proposals")]
[Authorize]
public class PriceProposalsController(PriceProposalService proposals) : ControllerBase
{
    private Guid UserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>The officer's queue: listings whose latest proposal has the given status.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Officer)]
    public async Task<List<ListingDto>> List([FromQuery] string status = SuggestionStatus.Proposed, CancellationToken ct = default)
    {
        var listings = await proposals.Listings
            .Where(l => l.PriceSuggestions.Any(s => s.Status == status))
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync(ct);
        return [.. listings.Select(PriceProposalService.ToDto).Where(l => l.PriceSuggestion?.Status == status)];
    }

    /// <summary>Requests a proposal again, for a listing saved while the agent was down or after a rejection.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Farmer)]
    public async Task<IActionResult> Start(StartProposalDto dto, CancellationToken ct)
    {
        var listing = await proposals.Listings
            .FirstOrDefaultAsync(l => l.Id == dto.ListingId && l.FarmerId == UserId, ct);
        if (listing is null) return NotFound(new { error = "Listing not found." });

        return await Run(async () =>
        {
            await proposals.StartAsync(listing, ct);
            return PriceProposalService.ToDto(listing);
        });
    }

    [HttpPost("{id:guid}/approve")]
    [Authorize(Roles = Roles.Officer)]
    public Task<IActionResult> Approve(Guid id, DecisionDto dto, CancellationToken ct) => Decide(id, true, dto.Note, ct);

    [HttpPost("{id:guid}/reject")]
    [Authorize(Roles = Roles.Officer)]
    public async Task<IActionResult> Reject(Guid id, DecisionDto dto, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(dto.Note)
            ? BadRequest(new { error = "A reason is required to reject." })
            : await Decide(id, false, dto.Note, ct);

    private Task<IActionResult> Decide(Guid id, bool approve, string? note, CancellationToken ct) => Run(async () =>
    {
        var suggestion = await proposals.DecideAsync(id, approve, UserId, note, ct);
        return PriceProposalService.ToDto(await proposals.Listings.FirstAsync(l => l.Id == suggestion.ListingId, ct));
    });

    private async Task<IActionResult> Run(Func<Task<ListingDto>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (AgentConflictException ex)
        {
            return Conflict(new { error = ex.Message });
        }
        catch (AgentUnavailableException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "The pricing agent is unavailable. Nothing was changed; try again shortly." });
        }
    }
}
