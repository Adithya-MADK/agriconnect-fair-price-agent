using System.ComponentModel.DataAnnotations;

namespace FairPrice.Api.Models;

/// <summary>
/// One row on the "Today's Prices" page. This table decides which crops appear;
/// the price shown is always computed live by the agent, never stored here.
/// </summary>
public class TodayPriceCatalogItem
{
    public Guid Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(50)] public string Category { get; set; } = "";
    [MaxLength(10)] public string Unit { get; set; } = "kg";
    [MaxLength(100)] public string DefaultRegion { get; set; } = "";
    [MaxLength(1000)] public string? ImageUrl { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
