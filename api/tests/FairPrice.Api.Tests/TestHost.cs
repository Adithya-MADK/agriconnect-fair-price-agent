using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FairPrice.Api.Data;
using FairPrice.Api.Dtos;
using FairPrice.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;

namespace FairPrice.Api.Tests;

/// <summary>Stands in for the Python agent service and remembers what it was sent.</summary>
public class FakeAgent : HttpMessageHandler
{
    private readonly Dictionary<string, string> _workflows = [];

    public bool Down { get; set; }
    public string StartStatus { get; set; } = "PendingOfficerApproval";
    public List<(string Method, string Path, string Body, string? Secret)> Calls { get; } = [];

    /// <summary>Simulates a decision that reached the agent but not the API's database.</summary>
    public void Decide(string status)
    {
        foreach (var id in _workflows.Keys.ToList()) _workflows[id] = status;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath.Trim('/');
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        request.Headers.TryGetValues("X-Internal-Api-Secret", out var secret);
        lock (Calls) Calls.Add((request.Method.Method, path, body, secret?.FirstOrDefault()));

        if (Down) throw new HttpRequestException("connection refused");

        if (path == "agents/fair-price")
            return Json("""
                {"suggestedPriceMin":184.47,"suggestedPriceMax":212.24,"confidence":0.97,"reasoningSummary":"because",
                 "benchmarkWholesale":200,"change24hPercent":null,"trendDirection":"Unknown","dataSource":"offline_estimate"}
                """);

        var parts = path.Split('/');
        if (path == "workflows")
        {
            var id = JsonDocument.Parse(body).RootElement.GetProperty("threadId").GetString()!;
            _workflows[id] = StartStatus;
            return State(id);
        }

        var threadId = parts[1];
        if (!_workflows.TryGetValue(threadId, out var status)) return new HttpResponseMessage(HttpStatusCode.NotFound);
        if (parts.Length == 3)
        {
            if (status != "PendingOfficerApproval") return new HttpResponseMessage(HttpStatusCode.Conflict);
            _workflows[threadId] = parts[2] == "approve" ? "Approved" : "Rejected";
        }
        return State(threadId);
    }

    private HttpResponseMessage State(string id) => Json($$"""
        {"threadId":"{{id}}","status":"{{_workflows[id]}}",
         "proposal":{"suggestedPriceMin":184.47,"suggestedPriceMax":212.24,"confidence":0.97,
                     "reasoningSummary":"because","dataSource":"dambulla_dec_live"},
         "validation":{"passed":true,"summary":"Validation PASSED"},"anomalyInvestigation":null}
        """);

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}

public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _db = new("Data Source=:memory:");

    public FakeAgent Agent { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _db.Open();
        builder.UseSetting("Agent:InternalApiSecret", "test-secret");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<FairPriceDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<FairPriceDbContext>>();
            services.AddDbContext<FairPriceDbContext>(o => o.UseSqlite(_db));
            services.AddHttpClient<AgentClient>().ConfigurePrimaryHttpMessageHandler(() => Agent);
        });
    }

    public async Task<HttpClient> SignInAsync(string email)
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginDto(email, "demo-password"));
        var auth = await response.Content.ReadFromJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.Token);
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _db.Dispose();
    }
}
