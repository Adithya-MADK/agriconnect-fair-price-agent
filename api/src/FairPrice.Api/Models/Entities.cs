using System.ComponentModel.DataAnnotations;

namespace FairPrice.Api.Models;

public static class Roles
{
    public const string Farmer = "Farmer";
    public const string Officer = "Officer";
}

public static class ListingStatus
{
    public const string PendingApproval = "PendingApproval";
    public const string Published = "Published";
    public const string Rejected = "Rejected";
}

public static class SuggestionStatus
{
    public const string Proposed = "Proposed";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public class User
{
    public Guid Id { get; set; }
    [MaxLength(100)] public string FullName { get; set; } = "";
    [MaxLength(150)] public string Email { get; set; } = "";
    [MaxLength(255)] public string PasswordHash { get; set; } = "";
    [MaxLength(20)] public string Role { get; set; } = Roles.Farmer;
}

public class Crop
{
    public Guid Id { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
    [MaxLength(50)] public string Category { get; set; } = "";
}

public class Region
{
    public Guid Id { get; set; }
    [MaxLength(80)] public string Name { get; set; } = "";
}
