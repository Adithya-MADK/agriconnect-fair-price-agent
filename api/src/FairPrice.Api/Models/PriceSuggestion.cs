using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FairPrice.Api.Models;

public class PriceSuggestion
{
    public Guid Id { get; set; }
    public Guid ListingId { get; set; }
    public Listing Listing { get; set; } = null!;

    [Column(TypeName = "decimal(12,2)")]
    public decimal SuggestedPriceMin { get; set; }

    [Column(TypeName = "decimal(12,2)")]
    public decimal SuggestedPriceMax { get; set; }

    [Column(TypeName = "decimal(4,3)")]
    public decimal Confidence { get; set; } // 0.000 to 1.000

    public string ReasoningSummary { get; set; } = "";

    public Guid AgentWorkflowId { get; set; }
    public PriceWorkflow AgentWorkflow { get; set; } = null!;

    [MaxLength(20)] public string Status { get; set; } = SuggestionStatus.Proposed;

    // A proposal that fails deterministic validation is never shown to an officer;
    // distinct from an officer choosing Reject.
    public bool AutoRejectedByValidation { get; set; }

    [MaxLength(2000)] public string? ValidationSummary { get; set; }

    /// <summary>"AgriculturalOfficerReview", or "SeniorOfficerReview" when escalated.</summary>
    [MaxLength(60)] public string CheckpointName { get; set; } = "AgriculturalOfficerReview";

    /// <summary>Why the graph escalated this proposal, one reason per line.</summary>
    public string EscalationReasons { get; set; } = "";

    [MaxLength(40)] public string DataSource { get; set; } = "";

    // Officer decision audit trail
    public Guid? DecidedByUserId { get; set; }
    public DateTime? DecidedAt { get; set; }
    [MaxLength(1000)] public string? OfficerNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
