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
        (string Name, string Category, string Region, string Photo)[] produce =
        [
            ("Tomatoes", "Vegetables", "Dambulla", "1592924357228-91a4daadcfea"),
            ("Carrots", "Vegetables", "Nuwara Eliya", "1598170845058-32b9d6a5c317"),
            ("Potatoes", "Vegetables", "Nuwara Eliya", "1518977676601-b53f82aba655"),
            ("Onions", "Vegetables", "Dambulla", "1618512496248-a07fe83aa8cb"),
            ("Beans", "Vegetables", "Kandy", "1567375698348-5d9d5ae10c3a"),
            ("Brinjal (Eggplant)", "Vegetables", "Dambulla", "1613881553903-4bedfcea4dd1"),
            ("Coconut", "Fruits", "Kurunegala", "1544376798-89aa6b82c6cd"),
            ("Rice (Keeri Samba)", "Grains", "Anuradhapura", "1586201375761-83865001e31c")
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
                Unit = p.Name == "Coconut" ? "nut" : "kg", DisplayOrder = i,
                ImageUrl = $"https://images.unsplash.com/photo-{p.Photo}?w=500&auto=format&fit=crop"
            });
        }

        await db.SaveChangesAsync();
    }
}
