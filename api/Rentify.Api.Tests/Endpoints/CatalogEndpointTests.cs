using System.Net;
using System.Text.Json;
using Rentify.Api.Data.Entities;
using Xunit;

namespace Rentify.Api.Tests.Endpoints;

public sealed class CatalogEndpointTests
{
    [Fact]
    public async Task GetItems_ReturnsActiveListingsWithPersistedMetadata()
    {
        await using var factory = new ApiFactory();
        await factory.SeedAsync(context =>
        {
            context.Users.Add(new LegacyUser
            {
                Id = 12,
                FullName = "Renter Example",
                Email = "renter@example.test",
                PasswordHash = "not-used",
                Status = "active",
                JoinedDate = new DateOnly(2024, 1, 1),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            context.Users.Add(new LegacyUser
            {
                Id = 7,
                FullName = "Listing Owner",
                Email = "owner@example.test",
                PasswordHash = "not-used",
                AvatarUrl = "owner.png",
                Status = "active",
                JoinedDate = new DateOnly(2023, 6, 1),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            context.Categories.Add(new LegacyCategory { Id = 3, Name = "Cameras", Slug = "cameras" });
            context.Locations.Add(new LegacyLocation { Id = 9, City = "Manila", State = "NCR" });
            context.Listings.AddRange(
                new LegacyListing
                {
                    Id = 4,
                    OwnerId = 7,
                    Title = "Camera",
                    Description = "A persisted camera listing.",
                    Price = 100m,
                    PricePeriod = "day",
                    IsFeatured = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    CategoryId = 3
                },
                new LegacyListing
                {
                    Id = 5,
                    OwnerId = 7,
                    Title = "Inactive camera",
                    Price = 50m,
                    PricePeriod = "day",
                    IsActive = false,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                });
            context.ItemImages.Add(new LegacyItemImage
            {
                Id = 1,
                ItemId = 4,
                ImageUrl = "camera.jpg",
                IsPrimary = true,
                SortOrder = 0
            });
            context.ItemLocations.Add(new LegacyItemLocation { ItemId = 4, LocationId = 9 });
            context.ItemReviews.Add(new LegacyItemReview
            {
                Id = 1,
                ItemId = 4,
                ReviewerName = "Customer",
                Rating = 5,
                Comment = "Great",
                CreatedAt = DateTime.UtcNow
            });
            context.Features.Add(new LegacyFeature { Id = 10, Name = "Optical zoom" });
            context.ItemFeatures.Add(new LegacyItemFeature { ItemId = 4, FeatureId = 10 });
        });

        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/api/items");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = json.RootElement.EnumerateArray().ToArray();
        var item = Assert.Single(items);
        Assert.Equal(4, item.GetProperty("id").GetInt32());
        Assert.Equal("cameras", item.GetProperty("category").GetString());
        Assert.Equal("camera.jpg", item.GetProperty("image").GetString());
        Assert.Equal("Listing Owner", item.GetProperty("owner").GetString());
        Assert.Equal("Manila, NCR", item.GetProperty("location").GetString());
        Assert.Equal(5m, item.GetProperty("rating").GetDecimal());
        Assert.Equal(1, item.GetProperty("reviews").GetInt32());
        Assert.Equal("Optical zoom", item.GetProperty("features")[0].GetString());
    }

    [Fact]
    public async Task GetItem_Returns404WhenListingDoesNotExist()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/items/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
