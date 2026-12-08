using System.ComponentModel.DataAnnotations;

namespace FairPrice.Api.Dtos;

public record LoginDto([Required] string Email, [Required] string Password);

public record AuthResponseDto(string Token, Guid UserId, string FullName, string Role);

public record ReferenceItemDto(Guid Id, string Name);

public class CreateListingDto
{
    [Required] public Guid? CropId { get; set; }
    [Required] public Guid? RegionId { get; set; }
    [Range(0.01, 1_000_000)] public decimal Quantity { get; set; }
    [Required, RegularExpression("^[ABC]$")] public string ClaimedGrade { get; set; } = "B";
    [Range(0.01, 10_000_000)] public decimal? MinPrice { get; set; }
    [MaxLength(2000)] public string? Description { get; set; }
}

public record PriceSuggestionDto(
    Guid Id,
    decimal SuggestedPriceMin,
    decimal SuggestedPriceMax,
    decimal Confidence,
    string ReasoningSummary,
    string Status,
    bool AutoRejectedByValidation,
    string? ValidationSummary,
    string CheckpointName,
    string[] EscalationReasons,
    string DataSource,
    string? OfficerNote,
    DateTime CreatedAt,
    DateTime? DecidedAt);

public record ListingDto(
    Guid Id,
    string CropName,
    string RegionName,
    string FarmerName,
    decimal Quantity,
    string Unit,
    string ClaimedGrade,
    string Status,
    decimal? MinPrice,
    decimal? ApprovedPriceMin,
    decimal? ApprovedPriceMax,
    DateTime CreatedAt,
    PriceSuggestionDto? PriceSuggestion);

public record StartProposalDto([Required] Guid? ListingId);

public record DecisionDto([MaxLength(1000)] string? Note);
