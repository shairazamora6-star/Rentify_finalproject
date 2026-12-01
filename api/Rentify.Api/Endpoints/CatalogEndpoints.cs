using Microsoft.EntityFrameworkCore;
using Rentify.Api.Contracts;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Endpoints;

public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/items", GetItemsAsync);
        endpoints.MapGet("/api/items/{id:int}", GetItemAsync);
        return endpoints;
    }

    private static async Task<IResult> GetItemsAsync(
        RentifyDbContext db,
        CancellationToken cancellationToken)
    {
        var listings = await db.Listings
            .AsNoTracking()
            .Where(item => item.IsActive)
            .OrderByDescending(item => item.IsFeatured)
            .ThenByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return Results.Ok(await BuildResponsesAsync(db, listings, cancellationToken));
    }

    private static async Task<IResult> GetItemAsync(
        int id,
        RentifyDbContext db,
        CancellationToken cancellationToken)
    {
        var listing = await db.Listings
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id && item.IsActive, cancellationToken);

        if (listing is null)
        {
            return Results.NotFound(new { error = "Listing not found." });
        }

        var items = await BuildResponsesAsync(db, [listing], cancellationToken);
        return Results.Ok(items[0]);
    }

    private static async Task<IReadOnlyList<ItemResponse>> BuildResponsesAsync(
        RentifyDbContext db,
        IReadOnlyList<LegacyListing> listings,
        CancellationToken cancellationToken)
    {
        if (listings.Count == 0)
        {
            return [];
        }

        var itemIds = listings.Select(item => item.Id).ToArray();
        var categoryIds = listings
            .Where(item => item.CategoryId.HasValue)
            .Select(item => item.CategoryId!.Value)
            .Distinct()
            .ToArray();
        var ownerIds = listings.Select(item => item.OwnerId).Distinct().ToArray();

        var categories = await db.Categories.AsNoTracking()
            .Where(category => categoryIds.Contains(category.Id))
            .ToDictionaryAsync(category => category.Id, cancellationToken);
        var owners = await db.AdminUsers.AsNoTracking()
            .Where(owner => ownerIds.Contains(owner.Id))
            .ToDictionaryAsync(owner => owner.Id, cancellationToken);
        var images = await db.ItemImages.AsNoTracking()
            .Where(image => itemIds.Contains(image.ItemId))
            .OrderBy(image => image.ItemId)
            .ThenByDescending(image => image.IsPrimary)
            .ThenBy(image => image.SortOrder)
            .ToListAsync(cancellationToken);
        var locations = await (
            from link in db.ItemLocations.AsNoTracking()
            join location in db.Locations.AsNoTracking() on link.LocationId equals location.Id
            where itemIds.Contains(link.ItemId)
            orderby link.ItemId, link.LocationId
            select new { link.ItemId, location.City, location.State }
        ).ToListAsync(cancellationToken);
        var reviews = await db.ItemReviews.AsNoTracking()
            .Where(review => itemIds.Contains(review.ItemId))
            .OrderByDescending(review => review.CreatedAt)
            .ToListAsync(cancellationToken);
        var features = await (
            from link in db.ItemFeatures.AsNoTracking()
            join feature in db.Features.AsNoTracking() on link.FeatureId equals feature.Id
            where itemIds.Contains(link.ItemId)
            orderby link.ItemId, feature.Name
            select new { link.ItemId, feature.Name }
        ).ToListAsync(cancellationToken);

        var imagesByItem = images.GroupBy(image => image.ItemId)
            .ToDictionary(group => group.Key, group => group.Select(image => image.ImageUrl).ToArray());
        var locationsByItem = locations
            .GroupBy(location => location.ItemId)
            .ToDictionary(group => group.Key, group => group.First());
        var reviewsByItem = reviews.GroupBy(review => review.ItemId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var featuresByItem = features.GroupBy(feature => feature.ItemId)
            .ToDictionary(group => group.Key, group => group.Select(feature => feature.Name).ToArray());

        return listings.Select(item =>
        {
            imagesByItem.TryGetValue(item.Id, out var itemImages);
            locationsByItem.TryGetValue(item.Id, out var location);
            reviewsByItem.TryGetValue(item.Id, out var itemReviews);
            featuresByItem.TryGetValue(item.Id, out var itemFeatures);
            categories.TryGetValue(item.CategoryId ?? 0, out var category);
            owners.TryGetValue(item.OwnerId, out var owner);

            var reviewList = itemReviews ?? [];
            var imageList = itemImages ?? [];
            var displayLocation = location is null
                ? null
                : string.Join(", ", new[] { location.City, location.State }
                    .Where(part => !string.IsNullOrWhiteSpace(part)));

            return new ItemResponse(
                item.Id,
                item.Title,
                item.Description,
                item.Price,
                item.PricePeriod,
                category?.Slug,
                imageList.FirstOrDefault(),
                imageList,
                reviewList.Length == 0 ? null : reviewList.Average(review => (decimal)review.Rating),
                reviewList.Length,
                reviewList.Select(review => new ItemReviewResponse(
                    review.ReviewerName,
                    review.CreatedAt,
                    review.Rating,
                    review.Comment)).ToArray(),
                owner?.FullName,
                owner?.AvatarUrl,
                item.OwnerId,
                string.IsNullOrEmpty(displayLocation) ? null : displayLocation,
                item.IsFeatured,
                item.IsActive,
                itemFeatures ?? []);
        }).ToArray();
    }
}
