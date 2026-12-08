using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FairPrice.Api.Dtos;

namespace FairPrice.Api.Services;

public record ListingContext(
    string CropId, string CropName, string RegionId, string RegionName, decimal Quantity, string ClaimedGrade);

public record AgentProposal(
    decimal SuggestedPriceMin, decimal SuggestedPriceMax, decimal Confidence,
    string ReasoningSummary, string DataSource);

public record AgentValidation(bool Passed, string Summary);

public record AgentAnomaly(string[] Reasons);

public record AgentWorkflowState(
    string ThreadId, string Status, AgentProposal Proposal, AgentValidation Validation,
    AgentAnomaly? AnomalyInvestigation);

/// <summary>The agent service could not be reached or answered with an unexpected error.</summary>
public class AgentUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>The agent refused the action: unknown workflow, or not awaiting approval.</summary>
public class AgentConflictException(string message) : Exception(message);

public class AgentClient(HttpClient http, ILogger<AgentClient> logger)
{
    // The Python service uses camelCase field names.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private record FairPriceResponse(
        decimal SuggestedPriceMin, decimal SuggestedPriceMax, decimal Confidence, string ReasoningSummary,
        decimal BenchmarkWholesale, decimal? Change24hPercent, string TrendDirection, string DataSource);

    /// <summary>
    /// A one-off estimate. Never throws for an outage: it degrades to a clearly labelled,
    /// low-confidence figure so the form and the price page keep working.
    /// </summary>
    public async Task<PriceEstimateResultDto> EstimateFairPriceAsync(ListingContext context, CancellationToken ct = default)
    {
        try
        {
            var r = await SendAsync<FairPriceResponse>(HttpMethod.Post, "agents/fair-price", context, ct);
            return new PriceEstimateResultDto
            {
                Crop = context.CropName,
                Region = context.RegionName,
                Grade = context.ClaimedGrade,
                SuggestedPriceMin = r.SuggestedPriceMin,
                SuggestedPriceMax = r.SuggestedPriceMax,
                AveragePrice = Math.Round((r.SuggestedPriceMin + r.SuggestedPriceMax) / 2m, 2),
                Confidence = r.Confidence,
                ReasoningSummary = r.ReasoningSummary,
                BenchmarkWholesale = r.BenchmarkWholesale,
                Change24h = r.Change24hPercent,
                Trend = r.TrendDirection.ToLowerInvariant(),
                DataSource = r.DataSource
            };
        }
        catch (Exception ex) when (ex is AgentUnavailableException or AgentConflictException)
        {
            logger.LogWarning(ex, "Agent service unavailable; returning a labelled fallback estimate.");
            return FallbackEstimate(context);
        }
    }

    /// <summary>Runs the graph up to the officer approval pause.</summary>
    public Task<AgentWorkflowState> StartWorkflowAsync(
        string threadId, Guid listingId, ListingContext context, CancellationToken ct = default) =>
        SendAsync<AgentWorkflowState>(HttpMethod.Post, "workflows", new
        {
            threadId,
            objectiveText = $"Propose a fair price for {context.CropName} in {context.RegionName}",
            triggerEntityId = listingId.ToString(),
            listingContext = context
        }, ct);

    public Task<AgentWorkflowState> GetWorkflowAsync(string threadId, CancellationToken ct = default) =>
        SendAsync<AgentWorkflowState>(HttpMethod.Get, $"workflows/{threadId}", null, ct);

    /// <summary>Resumes the paused graph with the officer's decision.</summary>
    public Task<AgentWorkflowState> ResumeWorkflowAsync(
        string threadId, bool approve, Guid officerId, string? reason, CancellationToken ct = default) =>
        SendAsync<AgentWorkflowState>(
            HttpMethod.Post,
            $"workflows/{threadId}/{(approve ? "approve" : "reject")}",
            new { officerId = officerId.ToString(), reason },
            ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);

            using var response = await http.SendAsync(request, ct);
            if (response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.NotFound)
                throw new AgentConflictException($"Agent service answered {(int)response.StatusCode}.");
            if (!response.IsSuccessStatusCode)
                throw new AgentUnavailableException($"Agent service answered {(int)response.StatusCode}.");

            return await response.Content.ReadFromJsonAsync<T>(Json, ct)
                ?? throw new AgentUnavailableException("Agent service returned an empty body.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException
                                   && !ct.IsCancellationRequested)
        {
            throw new AgentUnavailableException("Agent service call failed.", ex);
        }
    }

    // Rough static anchors, used only while the agent service is down. Not market data.
    private static PriceEstimateResultDto FallbackEstimate(ListingContext context)
    {
        var crop = context.CropName.ToLowerInvariant();
        decimal wholesale = crop switch
        {
            _ when crop.Contains("tomato") => 250m,
            _ when crop.Contains("carrot") => 330m,
            _ when crop.Contains("potato") => 400m,
            _ when crop.Contains("onion") => 300m,
            _ when crop.Contains("rice") => 220m,
            _ when crop.Contains("coconut") => 120m,
            _ => 220m
        };
        var gradeMultiplier = context.ClaimedGrade switch { "A" => 1.15m, "C" => 0.85m, _ => 1.00m };
        var centre = wholesale * 0.88m * gradeMultiplier;
        var min = Math.Round(centre * 0.91m, 2);
        var max = Math.Round(centre * 1.09m, 2);

        return new PriceEstimateResultDto
        {
            Crop = context.CropName,
            Region = context.RegionName,
            Grade = context.ClaimedGrade,
            SuggestedPriceMin = min,
            SuggestedPriceMax = max,
            AveragePrice = Math.Round((min + max) / 2m, 2),
            Confidence = 0.30m,
            BenchmarkWholesale = wholesale,
            DataSource = "api_fallback",
            ReasoningSummary = "The pricing agent is unavailable. This is a rough static placeholder, not market data."
        };
    }
}
