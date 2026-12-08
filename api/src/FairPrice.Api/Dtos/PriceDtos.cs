namespace FairPrice.Api.Dtos;

public class PriceEstimateResultDto
{
    public string Crop { get; set; } = "";
    public string Region { get; set; } = "";
    public string Grade { get; set; } = "A";
    public decimal SuggestedPriceMin { get; set; }
    public decimal SuggestedPriceMax { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal Confidence { get; set; }
    public string ReasoningSummary { get; set; } = "";
    public decimal BenchmarkWholesale { get; set; }

    /// <summary>Change since the previous market day. Null when there is no price history.</summary>
    public decimal? Change24h { get; set; }

    /// <summary>rising, falling, stable or unknown.</summary>
    public string Trend { get; set; } = "unknown";

    /// <summary>dambulla_dec_live, offline_estimate or api_fallback.</summary>
    public string DataSource { get; set; } = "";
}

public class TodayPriceItemDto : PriceEstimateResultDto
{
    public string CropId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Unit { get; set; } = "kg";
    public string? ImageUrl { get; set; }
}

public class TodayPricesResponseDto
{
    public DateTime GeneratedAt { get; set; }
    public int TotalCrops { get; set; }
    public int LiveItems { get; set; }
    public string SelectedGrade { get; set; } = "A";
    public string SelectedRegion { get; set; } = "All Regions";
    public List<TodayPriceItemDto> Items { get; set; } = [];
}
