using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FairPrice.Api.Models;

public class Listing
{
    public Guid Id { get; set; }
    public Guid FarmerId { get; set; }
    public User Farmer { get; set; } = null!;
    public Guid CropId { get; set; }
    public Crop Crop { get; set; } = null!;
    public Guid RegionId { get; set; }
    public Region Region { get; set; } = null!;

    [Column(TypeName = "decimal(10,2)")]
    public decimal Quantity { get; set; }

    [MaxLength(10)] public string Unit { get; set; } = "kg";
    [MaxLength(5)] public string ClaimedGrade { get; set; } = "B";
    [MaxLength(20)] public string Status { get; set; } = ListingStatus.PendingApproval;

    /// <summary>The farmer's own floor price (optional).</summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? MinPrice { get; set; }

    /// <summary>Set only when an officer approves a price proposal.</summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? ApprovedPriceMin { get; set; }

    [Column(TypeName = "decimal(12,2)")]
    public decimal? ApprovedPriceMax { get; set; }

    [MaxLength(2000)] public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<PriceSuggestion> PriceSuggestions { get; set; } = [];
}
