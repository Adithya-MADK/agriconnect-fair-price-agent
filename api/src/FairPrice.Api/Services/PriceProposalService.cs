using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using FairPrice.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Services;

/// <summary>
/// Keeps the database in step with the agent's workflow. The agent decides what state
/// the run is in; a listing only gets a price after the agent confirms an approval.
/// </summary>
public class PriceProposalService(FairPriceDbContext db, AgentClient agent)
{
    public IQueryable<Listing> Listings => db.Listings
        .Include(l => l.Crop).Include(l => l.Region).Include(l => l.Farmer)
        .Include(l => l.PriceSuggestions);

    public async Task<PriceSuggestion> StartAsync(Listing listing, CancellationToken ct = default)
    {
        if (listing.PriceSuggestions.Any(s => s.Status is SuggestionStatus.Proposed or SuggestionStatus.Approved))
            throw new AgentConflictException("This listing already has a pending or approved price.");

        var threadId = Guid.NewGuid().ToString("N");
        var state = await agent.StartWorkflowAsync(threadId, listing.Id, new ListingContext(
            listing.CropId.ToString(), listing.Crop.Name, listing.RegionId.ToString(), listing.Region.Name,
            listing.Quantity, listing.ClaimedGrade), ct);

        var failed = state.Status == "RejectedByValidation";
        var workflow = new PriceWorkflow
        {
            Id = Guid.NewGuid(), ThreadId = threadId, Status = state.Status,
            CompletedAt = failed ? DateTime.UtcNow : null
        };
        var suggestion = new PriceSuggestion
        {
            Id = Guid.NewGuid(),
            ListingId = listing.Id,
            AgentWorkflow = workflow,
            SuggestedPriceMin = state.Proposal.SuggestedPriceMin,
            SuggestedPriceMax = state.Proposal.SuggestedPriceMax,
            Confidence = state.Proposal.Confidence,
            ReasoningSummary = state.Proposal.ReasoningSummary,
            DataSource = state.Proposal.DataSource,
            ValidationSummary = state.Validation.Summary,
            AutoRejectedByValidation = failed,
            Status = failed ? SuggestionStatus.Rejected : SuggestionStatus.Proposed,
            CheckpointName = state.AnomalyInvestigation is null ? "AgriculturalOfficerReview" : "SeniorOfficerReview",
            EscalationReasons = string.Join('\n', state.AnomalyInvestigation?.Reasons ?? [])
        };

        // Add through the context: the key is already set, so adding only to the navigation
        // would make EF treat the row as an existing one.
        db.PriceSuggestions.Add(suggestion);
        listing.Status = failed ? ListingStatus.Rejected : ListingStatus.PendingApproval;
        await db.SaveChangesAsync(ct);
        return suggestion;
    }

    public async Task<PriceSuggestion> DecideAsync(
        Guid suggestionId, bool approve, Guid officerId, string? note, CancellationToken ct = default)
    {
        var suggestion = await db.PriceSuggestions
            .Include(s => s.AgentWorkflow)
            .FirstOrDefaultAsync(s => s.Id == suggestionId, ct)
            ?? throw new KeyNotFoundException("Price proposal not found.");

        if (suggestion.Status != SuggestionStatus.Proposed)
            throw new AgentConflictException($"This proposal is already {suggestion.Status}.");

        var threadId = suggestion.AgentWorkflow.ThreadId;
        AgentWorkflowState state;
        try
        {
            state = await agent.ResumeWorkflowAsync(threadId, approve, officerId, note, ct);
        }
        catch (AgentConflictException)
        {
            // The agent may already hold a decision that never reached this database
            // (for example the save failed last time). Adopt the agent's answer.
            state = await agent.GetWorkflowAsync(threadId, ct);
            if (state.Status is not ("Approved" or "Rejected")) throw;
        }

        var listing = await Listings.FirstAsync(l => l.Id == suggestion.ListingId, ct);
        var approved = state.Status == "Approved";
        suggestion.Status = approved ? SuggestionStatus.Approved : SuggestionStatus.Rejected;
        suggestion.DecidedByUserId = officerId;
        suggestion.DecidedAt = DateTime.UtcNow;
        suggestion.OfficerNote = note;
        suggestion.AgentWorkflow.Status = state.Status;
        suggestion.AgentWorkflow.CompletedAt = DateTime.UtcNow;

        listing.Status = approved ? ListingStatus.Published : ListingStatus.Rejected;
        if (approved)
        {
            listing.ApprovedPriceMin = suggestion.SuggestedPriceMin;
            listing.ApprovedPriceMax = suggestion.SuggestedPriceMax;
        }

        await db.SaveChangesAsync(ct);
        return suggestion;
    }

    public static ListingDto ToDto(Listing l) => new(
        l.Id, l.Crop.Name, l.Region.Name, l.Farmer.FullName, l.Quantity, l.Unit, l.ClaimedGrade, l.Status,
        l.MinPrice, l.ApprovedPriceMin, l.ApprovedPriceMax, l.CreatedAt,
        l.PriceSuggestions.OrderByDescending(s => s.CreatedAt).Select(ToDto).FirstOrDefault());

    private static PriceSuggestionDto ToDto(PriceSuggestion s) => new(
        s.Id, s.SuggestedPriceMin, s.SuggestedPriceMax, s.Confidence, s.ReasoningSummary, s.Status,
        s.AutoRejectedByValidation, s.ValidationSummary, s.CheckpointName,
        s.EscalationReasons.Split('\n', StringSplitOptions.RemoveEmptyEntries),
        s.DataSource, s.OfficerNote, s.CreatedAt, s.DecidedAt);
}
