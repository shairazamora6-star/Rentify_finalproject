using System.Data;
using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Rentify.Api.Contracts;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Services;

public sealed class RentalService(RentifyDbContext db)
{
    private static readonly string[] ActiveStatuses = ["submitted", "under_review", "ready", "active"];
    private static readonly HashSet<string> PaymentMethods = new(StringComparer.Ordinal)
    {
        "gcash",
        "paymaya",
        "gotyme",
        "cod"
    };

    public async Task<IReadOnlyList<RentalResponse>> CreateAsync(
        ClaimsPrincipal renter,
        CreateRentalRequest request,
        CancellationToken cancellationToken)
    {
        var renterId = await GetActiveRenterIdAsync(renter, cancellationToken);
        var paymentMethod = request.PaymentMethod?.Trim().ToLowerInvariant();
        if (paymentMethod is null || !PaymentMethods.Contains(paymentMethod))
        {
            throw new RentalValidationException("paymentMethod", "Choose a supported payment method.");
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            throw new RentalValidationException("items", "Add at least one item to the reservation.");
        }

        var items = request.Items.Where(item => item is not null).ToArray();
        if (items.Length != request.Items.Count)
        {
            throw new RentalValidationException("items", "Every reservation item must be valid.");
        }

        if (items.Any(item => item.ItemId <= 0))
        {
            throw new RentalValidationException("items", "Every item must have a valid ID.");
        }

        if (items.Select(item => item.ItemId).Distinct().Count() != items.Length)
        {
            throw new RentalValidationException("items", "An item may only appear once per reservation.");
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (items.Any(item => item.StartDate < today || item.EndDate <= item.StartDate))
        {
            throw new RentalValidationException("items", "Rental dates must start today or later and end after they start.");
        }

        try
        {
            return await CreateWithinTransactionAsync(
                renterId,
                paymentMethod,
                items,
                cancellationToken);
        }
        catch (Exception exception) when (IsSqlDeadlock(exception))
        {
            throw new RentalConflictException("One or more items are no longer available for those dates.");
        }
    }

    public async Task<IReadOnlyList<RentalResponse>> GetForCustomerAsync(
        ClaimsPrincipal renter,
        CancellationToken cancellationToken)
    {
        var renterId = await GetActiveRenterIdAsync(renter, cancellationToken);
        var bookings = await db.RentalBookings.AsNoTracking()
            .Where(booking => booking.RenterId == renterId)
            .OrderByDescending(booking => booking.CreatedAt)
            .ToListAsync(cancellationToken);

        if (bookings.Count == 0)
        {
            return [];
        }

        var listingIds = bookings.Select(booking => booking.ListingId).Distinct().ToArray();
        var listings = await db.Listings.AsNoTracking()
            .Where(listing => listingIds.Contains(listing.Id))
            .ToDictionaryAsync(listing => listing.Id, cancellationToken);
        var images = await GetPrimaryImagesAsync(listingIds, cancellationToken);

        return bookings
            .Where(booking => listings.ContainsKey(booking.ListingId))
            .Select(booking => ToResponse(booking, listings[booking.ListingId], images))
            .ToArray();
    }

    private async Task<IReadOnlyList<RentalResponse>> CreateWithinTransactionAsync(
        int renterId,
        string paymentMethod,
        IReadOnlyList<CreateRentalItemRequest> items,
        CancellationToken cancellationToken)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        var listingIds = items.Select(item => item.ItemId).ToArray();
        var listings = await db.Listings.AsNoTracking()
            .Where(listing => listingIds.Contains(listing.Id) && listing.IsActive)
            .ToDictionaryAsync(listing => listing.Id, cancellationToken);
        if (listings.Count != listingIds.Length)
        {
            throw new RentalValidationException("items", "One or more selected listings are unavailable.");
        }
        if (listings.Values.Any(listing => listing.Price < 0))
        {
            throw new RentalValidationException("items", "A listing has an invalid rental price.");
        }

        var earliestStart = items.Min(item => item.StartDate);
        var latestEnd = items.Max(item => item.EndDate);
        var existingBookings = await db.RentalBookings.AsNoTracking()
            .Where(booking =>
                listingIds.Contains(booking.ListingId)
                && ActiveStatuses.Contains(booking.Status)
                && booking.StartDate < latestEnd
                && earliestStart < booking.EndDate)
            .ToListAsync(cancellationToken);
        if (items.Any(item => existingBookings.Any(booking =>
                booking.ListingId == item.ItemId
                && booking.StartDate < item.EndDate
                && item.StartDate < booking.EndDate)))
        {
            throw new RentalConflictException("One or more items are no longer available for those dates.");
        }

        var now = DateTime.UtcNow;
        var bookings = items.Select(item =>
        {
            var listing = listings[item.ItemId];
            var subtotal = decimal.Round(
                listing.Price * (item.EndDate.DayNumber - item.StartDate.DayNumber),
                2,
                MidpointRounding.AwayFromZero);
            var serviceFee = paymentMethod == "cod"
                ? 0m
                : decimal.Round(subtotal * 0.10m, 2, MidpointRounding.AwayFromZero);
            var damageInsurance = decimal.Round(
                subtotal * (paymentMethod == "cod" ? 0.05m : 0.08m),
                2,
                MidpointRounding.AwayFromZero);

            return new RentalBooking
            {
                RenterId = renterId,
                ListingId = item.ItemId,
                StartDate = item.StartDate,
                EndDate = item.EndDate,
                Status = "submitted",
                PaymentMethod = paymentMethod,
                Subtotal = subtotal,
                ServiceFee = serviceFee,
                DamageInsurance = damageInsurance,
                Total = decimal.Round(subtotal + serviceFee + damageInsurance, 2, MidpointRounding.AwayFromZero),
                CreatedAt = now
            };
        }).ToArray();

        db.RentalBookings.AddRange(bookings);
        await db.SaveChangesAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        var images = await GetPrimaryImagesAsync(listingIds, cancellationToken);
        return bookings
            .Select(booking => ToResponse(booking, listings[booking.ListingId], images))
            .ToArray();
    }

    private async Task<int> GetActiveRenterIdAsync(
        ClaimsPrincipal renter,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(renter.FindFirstValue(ClaimTypes.NameIdentifier), out var renterId))
        {
            throw new RentalAuthenticationException();
        }

        var isActive = await db.Users.AsNoTracking()
            .AnyAsync(user => user.Id == renterId && user.Status == "active", cancellationToken);
        if (!isActive)
        {
            throw new RentalAuthenticationException();
        }

        return renterId;
    }

    private async Task<IReadOnlyDictionary<int, string>> GetPrimaryImagesAsync(
        IReadOnlyCollection<int> listingIds,
        CancellationToken cancellationToken)
    {
        var images = await db.ItemImages.AsNoTracking()
            .Where(image => listingIds.Contains(image.ItemId))
            .OrderByDescending(image => image.IsPrimary)
            .ThenBy(image => image.SortOrder)
            .ToListAsync(cancellationToken);

        return images
            .GroupBy(image => image.ItemId)
            .ToDictionary(group => group.Key, group => group.First().ImageUrl);
    }

    private static RentalResponse ToResponse(
        RentalBooking booking,
        LegacyListing listing,
        IReadOnlyDictionary<int, string> images)
    {
        images.TryGetValue(listing.Id, out var image);
        return new RentalResponse(
            booking.Id,
            booking.ListingId,
            listing.Title,
            image,
            booking.StartDate,
            booking.EndDate,
            booking.Status,
            booking.PaymentMethod,
            booking.Subtotal,
            booking.ServiceFee,
            booking.DamageInsurance,
            booking.Total);
    }

    private static bool IsSqlDeadlock(Exception exception) =>
        (exception as SqlException ?? exception.GetBaseException() as SqlException)?.Number == 1205;
}

public sealed class RentalValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

public sealed class RentalConflictException(string message) : Exception(message);

public sealed class RentalAuthenticationException() : Exception;
