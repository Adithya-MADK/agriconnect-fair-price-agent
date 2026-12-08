using System.Net;
using System.Net.Http.Json;
using FairPrice.Api.Data;
using FairPrice.Api.Dtos;

namespace FairPrice.Api.Tests;

public class PriceEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    private static async Task<(Guid Crop, Guid Region)> ReferenceAsync(HttpClient client)
    {
        var crops = await client.GetFromJsonAsync<List<ReferenceItemDto>>("/api/reference/crops");
        var regions = await client.GetFromJsonAsync<List<ReferenceItemDto>>("/api/reference/regions");
        return (crops!.Single(c => c.Name == "Tomatoes").Id, regions!.Single(r => r.Name == "Dambulla").Id);
    }

    private async Task<ListingDto> CreateListingAsync()
    {
        var farmer = await _factory.SignInAsync(DbSeeder.FarmerEmail);
        var (crop, region) = await ReferenceAsync(farmer);
        var response = await farmer.PostAsJsonAsync("/api/listings",
            new { cropId = crop, regionId = region, quantity = 500, claimedGrade = "A" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ListingDto>())!;
    }

    [Fact]
    public async Task Prices_require_sign_in()
    {
        var response = await _factory.CreateClient().GetAsync("/api/prices/today");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Today_prices_prices_every_catalog_item_and_keeps_unknown_change_null()
    {
        var client = await _factory.SignInAsync(DbSeeder.FarmerEmail);
        var result = await client.GetFromJsonAsync<TodayPricesResponseDto>("/api/prices/today?grade=B");

        Assert.Equal(8, result!.TotalCrops);
        Assert.Equal(0, result.LiveItems);
        Assert.All(result.Items, i => Assert.Null(i.Change24h));
        Assert.All(result.Items, i => Assert.Equal("B", i.Grade));
    }

    [Fact]
    public async Task Estimate_degrades_to_a_labelled_fallback_when_the_agent_is_down()
    {
        var client = await _factory.SignInAsync(DbSeeder.FarmerEmail);
        var (crop, region) = await ReferenceAsync(client);
        _factory.Agent.Down = true;

        var result = await client.GetFromJsonAsync<PriceEstimateResultDto>(
            $"/api/prices/estimate?cropId={crop}&regionId={region}&quantity=100&grade=A");

        Assert.Equal("api_fallback", result!.DataSource);
        Assert.Equal(0.30m, result.Confidence);
        Assert.Null(result.Change24h);
    }

    [Fact]
    public async Task A_new_listing_waits_for_the_officer_and_has_no_price_yet()
    {
        var listing = await CreateListingAsync();

        Assert.Equal("PendingApproval", listing.Status);
        Assert.Equal("Proposed", listing.PriceSuggestion!.Status);
        Assert.Null(listing.ApprovedPriceMin);
    }

    [Fact]
    public async Task Approval_resumes_the_workflow_and_sets_the_listing_price()
    {
        var listing = await CreateListingAsync();
        var officer = await _factory.SignInAsync(DbSeeder.OfficerEmail);

        var queue = await officer.GetFromJsonAsync<List<ListingDto>>("/api/price-proposals");
        Assert.Single(queue!);

        var url = $"/api/price-proposals/{listing.PriceSuggestion!.Id}/approve";
        var approved = await (await officer.PostAsJsonAsync(url, new { })).Content.ReadFromJsonAsync<ListingDto>();

        Assert.Equal("Published", approved!.Status);
        Assert.Equal(184.47m, approved.ApprovedPriceMin);
        Assert.Contains(_factory.Agent.Calls, c => c.Path.EndsWith("/approve"));
        Assert.All(_factory.Agent.Calls, c => Assert.Equal("test-secret", c.Secret));
        Assert.Equal(HttpStatusCode.Conflict, (await officer.PostAsJsonAsync(url, new { })).StatusCode);
    }

    [Fact]
    public async Task Rejection_needs_a_reason_and_sets_no_price()
    {
        var listing = await CreateListingAsync();
        var officer = await _factory.SignInAsync(DbSeeder.OfficerEmail);
        var url = $"/api/price-proposals/{listing.PriceSuggestion!.Id}/reject";

        Assert.Equal(HttpStatusCode.BadRequest, (await officer.PostAsJsonAsync(url, new { })).StatusCode);

        var response = await officer.PostAsJsonAsync(url, new { note = "Too high" });
        var rejected = await response.Content.ReadFromJsonAsync<ListingDto>();
        Assert.Equal("Rejected", rejected!.Status);
        Assert.Null(rejected.ApprovedPriceMin);
        Assert.Equal("Too high", rejected.PriceSuggestion!.OfficerNote);
    }

    [Fact]
    public async Task A_farmer_cannot_approve()
    {
        var listing = await CreateListingAsync();
        var farmer = await _factory.SignInAsync(DbSeeder.FarmerEmail);

        var response = await farmer.PostAsJsonAsync($"/api/price-proposals/{listing.PriceSuggestion!.Id}/approve", new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Agent_outage_changes_nothing_on_approval()
    {
        var listing = await CreateListingAsync();
        var officer = await _factory.SignInAsync(DbSeeder.OfficerEmail);
        _factory.Agent.Down = true;

        var response = await officer.PostAsJsonAsync($"/api/price-proposals/{listing.PriceSuggestion!.Id}/approve", new { });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Single((await officer.GetFromJsonAsync<List<ListingDto>>("/api/price-proposals"))!);
    }

    [Fact]
    public async Task A_decision_the_agent_already_holds_is_adopted()
    {
        var listing = await CreateListingAsync();
        var officer = await _factory.SignInAsync(DbSeeder.OfficerEmail);
        _factory.Agent.Decide("Rejected");

        var response = await officer.PostAsJsonAsync($"/api/price-proposals/{listing.PriceSuggestion!.Id}/approve", new { });
        var result = await response.Content.ReadFromJsonAsync<ListingDto>();

        Assert.Equal("Rejected", result!.Status);
        Assert.Null(result.ApprovedPriceMin);
    }

    [Fact]
    public async Task Listing_is_saved_without_a_proposal_when_the_agent_is_down_and_can_retry()
    {
        _factory.Agent.Down = true;
        var listing = await CreateListingAsync();
        Assert.Null(listing.PriceSuggestion);

        _factory.Agent.Down = false;
        var farmer = await _factory.SignInAsync(DbSeeder.FarmerEmail);
        var response = await farmer.PostAsJsonAsync("/api/price-proposals", new { listingId = listing.Id });
        var retried = await response.Content.ReadFromJsonAsync<ListingDto>();

        Assert.Equal("Proposed", retried!.PriceSuggestion!.Status);
    }

    [Fact]
    public async Task A_proposal_failing_validation_never_reaches_the_officer()
    {
        _factory.Agent.StartStatus = "RejectedByValidation";
        var listing = await CreateListingAsync();

        Assert.True(listing.PriceSuggestion!.AutoRejectedByValidation);
        var officer = await _factory.SignInAsync(DbSeeder.OfficerEmail);
        Assert.Empty((await officer.GetFromJsonAsync<List<ListingDto>>("/api/price-proposals"))!);
    }
}
