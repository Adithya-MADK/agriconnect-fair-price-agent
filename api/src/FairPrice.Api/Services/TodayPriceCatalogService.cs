using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Services;

/// <summary>Builds the "Today's Prices" page from the catalog, pricing each item with the agent.</summary>
public class TodayPriceCatalogService(FairPriceDbContext db, AgentClient agent)
{
    public async Task<TodayPricesResponseDto> GetLivePrices(string? region, string? grade, CancellationToken ct = default)
    {
        var gradeValue = grade?.ToUpperInvariant() is "B" or "C" ? grade.ToUpperInvariant() : "A";
        var regionFilter = string.IsNullOrWhiteSpace(region) || region == "All" ? null : region;

        var catalog = await db.TodayPriceCatalogItems
            .Where(t => t.IsActive)
            .OrderBy(t => t.DisplayOrder).ThenBy(t => t.Name)
            .ToListAsync(ct);

        // One estimate per item, concurrently: sequential calls make the page painfully slow.
        var items = await Task.WhenAll(catalog.Select(async c =>
        {
            var target = regionFilter ?? c.DefaultRegion;
            var e = await agent.EstimateFairPriceAsync(
                new ListingContext(c.Id.ToString(), c.Name, target, target, 100m, gradeValue), ct);

            return new TodayPriceItemDto
            {
                CropId = c.Id.ToString(), Name = c.Name, Category = c.Category, Unit = c.Unit, ImageUrl = c.ImageUrl,
                Crop = c.Name, Region = target, Grade = gradeValue,
                SuggestedPriceMin = e.SuggestedPriceMin, SuggestedPriceMax = e.SuggestedPriceMax,
                AveragePrice = e.AveragePrice, Confidence = e.Confidence, ReasoningSummary = e.ReasoningSummary,
                BenchmarkWholesale = e.BenchmarkWholesale, Change24h = e.Change24h, Trend = e.Trend,
                DataSource = e.DataSource
            };
        }));

        return new TodayPricesResponseDto
        {
            GeneratedAt = DateTime.UtcNow,
            TotalCrops = items.Length,
            LiveItems = items.Count(i => i.DataSource == "dambulla_dec_live"),
            SelectedGrade = gradeValue,
            SelectedRegion = regionFilter ?? "All Regions",
            Items = [.. items]
        };
    }
}
