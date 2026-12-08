using FairPrice.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FairPrice.Api.Data;

public class FairPriceDbContext(DbContextOptions<FairPriceDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Crop> Crops => Set<Crop>();
    public DbSet<Region> Regions => Set<Region>();
    public DbSet<Listing> Listings => Set<Listing>();
    public DbSet<PriceSuggestion> PriceSuggestions => Set<PriceSuggestion>();
    public DbSet<PriceWorkflow> PriceWorkflows => Set<PriceWorkflow>();
    public DbSet<TodayPriceCatalogItem> TodayPriceCatalogItems => Set<TodayPriceCatalogItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<User>().HasIndex(u => u.Email).IsUnique();
        model.Entity<PriceWorkflow>().HasIndex(w => w.ThreadId).IsUnique();
        model.Entity<Listing>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Listing_Quantity", "\"Quantity\" > 0");
            t.HasCheckConstraint("CK_Listing_MinPrice", "\"MinPrice\" IS NULL OR \"MinPrice\" > 0");
        });
    }
}
