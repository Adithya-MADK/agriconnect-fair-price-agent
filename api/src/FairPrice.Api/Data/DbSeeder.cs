using FairPrice.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Data;

/// <summary>Demo reference data and one demo user per role. Runs once, on an empty database.</summary>
public static class DbSeeder
{
    public const string OfficerEmail = "officer@demo.local";
    public const string FarmerEmail = "farmer@demo.local";

    public static async Task SeedAsync(FairPriceDbContext db, string demoPassword)
    {
        await db.Database.EnsureCreatedAsync();
        if (await db.Users.AnyAsync()) return;

        var hasher = new PasswordHasher<User>();
        foreach (var (email, name, role) in new[]
        {
            (OfficerEmail, "Demo Officer", Roles.Officer),
            (FarmerEmail, "Demo Farmer", Roles.Farmer)
        })
        {
            var user = new User { Id = Guid.NewGuid(), Email = email, FullName = name, Role = role };
            user.PasswordHash = hasher.HashPassword(user, demoPassword);
            db.Users.Add(user);
        }

        // Names must match the agent's curated crop mapping (tools/crop_mapping.py).
        (string Name, string Category, string Region)[] produce =
        [
            ("Tomatoes", "Vegetables", "Dambulla"),
            ("Carrots", "Vegetables", "Nuwara Eliya"),
            ("Potatoes", "Vegetables", "Nuwara Eliya"),
            ("Onions", "Vegetables", "Dambulla"),
            ("Beans", "Vegetables", "Kandy"),
            ("Brinjal (Eggplant)", "Vegetables", "Dambulla"),
            ("Coconut", "Fruits", "Kurunegala"),
            ("Rice (Keeri Samba)", "Grains", "Anuradhapura")
        ];

        foreach (var name in new[] { "Dambulla", "Nuwara Eliya", "Kandy", "Kurunegala", "Anuradhapura", "Colombo" })
            db.Regions.Add(new Region { Id = Guid.NewGuid(), Name = name });

        for (var i = 0; i < produce.Length; i++)
        {
            var p = produce[i];
            db.Crops.Add(new Crop { Id = Guid.NewGuid(), Name = p.Name, Category = p.Category });
            db.TodayPriceCatalogItems.Add(new TodayPriceCatalogItem
            {
                Id = Guid.NewGuid(), Name = p.Name, Category = p.Category, DefaultRegion = p.Region,
                Unit = p.Name == "Coconut" ? "nut" : "kg", DisplayOrder = i
            });
        }

        await db.SaveChangesAsync();
    }
}
