namespace Rentify.Api.Data.Entities;

public sealed class LegacyUser
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Status { get; set; } = "";
    public DateOnly JoinedDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string? AvatarUrl { get; set; }
}

public sealed class LegacyAdminUser
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string? AvatarUrl { get; set; }
    public string? Email { get; set; }
}

public sealed class LegacyListing
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public int? CategoryId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string PricePeriod { get; set; } = "day";
    public bool IsFeatured { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed class LegacyCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
}

public sealed class LegacyItemImage
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string ImageUrl { get; set; } = "";
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
}

public sealed class LegacyLocation
{
    public int Id { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
}

public sealed class LegacyItemLocation
{
    public int ItemId { get; set; }
    public int LocationId { get; set; }
}

public sealed class LegacyItemReview
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string? ReviewerName { get; set; }
    public byte Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class LegacyFeature
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class LegacyItemFeature
{
    public int ItemId { get; set; }
    public int FeatureId { get; set; }
}

public sealed class LegacyUserAddress
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string? City { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class RentalBooking
{
    public int Id { get; set; }
    public int RenterId { get; set; }
    public int ListingId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Status { get; set; } = "";
    public string PaymentMethod { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal DamageInsurance { get; set; }
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; }
}
