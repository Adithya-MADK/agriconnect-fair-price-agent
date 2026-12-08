using System.Security.Cryptography;
using System.Text;
using FairPrice.Api.Data;
using FairPrice.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddControllers();
builder.Services.AddDbContext<FairPriceDbContext>(o => o.UseNpgsql(config.GetConnectionString("Default")));

builder.Services.AddHttpClient<AgentClient>(http =>
{
    http.BaseAddress = new Uri((config["Agent:BaseUrl"] ?? "http://localhost:8000").TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(60);
    var secret = config["Agent:InternalApiSecret"];
    if (!string.IsNullOrEmpty(secret)) http.DefaultRequestHeaders.Add("X-Internal-Api-Secret", secret);
});
builder.Services.AddScoped<TodayPriceCatalogService>();
builder.Services.AddScoped<PriceProposalService>();

// No signing key is committed. Without Jwt:Key a random one is made at startup,
// so tokens simply stop working after a restart.
var keyBytes = string.IsNullOrWhiteSpace(config["Jwt:Key"])
    ? RandomNumberGenerator.GetBytes(32)
    : Encoding.UTF8.GetBytes(config["Jwt:Key"]!);
var signingKey = new SymmetricSecurityKey(keyBytes);
builder.Services.AddSingleton(new TokenService(signingKey));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = TokenService.Issuer,
        ValidAudience = TokenService.Issuer,
        IssuerSigningKey = signingKey
    });
builder.Services.AddAuthorization();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(
        scope.ServiceProvider.GetRequiredService<FairPriceDbContext>(),
        config["Seed:DemoPassword"] ?? "demo-password");
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", () => new { status = "healthy" });
app.Run();

public partial class Program;
