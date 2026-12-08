using System.Net;
using FairPrice.Api.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace FairPrice.Api.Tests;

public class AgentClientTests
{
    private static readonly ListingContext Context = new("c", "Tomatoes", "r", "Dambulla", 500m, "A");

    private static AgentClient Client(HttpMessageHandler handler) =>
        new(new HttpClient(handler) { BaseAddress = new Uri("http://agent/") }, NullLogger<AgentClient>.Instance);

    private class Status(HttpStatusCode code, string body = "") : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
    }

    [Fact]
    public async Task Sends_camel_case_json_and_maps_the_answer()
    {
        var agent = new FakeAgent();

        var result = await Client(agent).EstimateFairPriceAsync(Context);

        Assert.Contains("\"cropName\":\"Tomatoes\"", agent.Calls[0].Body);
        Assert.Contains("\"claimedGrade\":\"A\"", agent.Calls[0].Body);
        Assert.Equal(198.36m, result.AveragePrice);
        Assert.Equal("unknown", result.Trend);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public async Task A_broken_agent_means_a_labelled_fallback_estimate(HttpStatusCode code, string body)
    {
        var result = await Client(new Status(code, body)).EstimateFairPriceAsync(Context);
        Assert.Equal("api_fallback", result.DataSource);
    }

    [Fact]
    public async Task Workflow_calls_never_fake_a_result()
    {
        var down = Client(new FakeAgent { Down = true });
        await Assert.ThrowsAsync<AgentUnavailableException>(
            () => down.StartWorkflowAsync("t", Guid.NewGuid(), Context));

        var conflict = Client(new Status(HttpStatusCode.Conflict));
        await Assert.ThrowsAsync<AgentConflictException>(
            () => conflict.ResumeWorkflowAsync("t", true, Guid.NewGuid(), null));
    }
}
