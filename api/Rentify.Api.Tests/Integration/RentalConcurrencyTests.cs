using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Rentify.Api.Contracts;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;
using Rentify.Api.Services;
using Xunit;

namespace Rentify.Api.Tests.Integration;

public sealed class RentalConcurrencyTests
{
    [SqlServerFact]
    public async Task ConcurrentRequestsForTheSameDatesCreateOneBookingAndNoPartialMultiItemRows()
    {
        var connectionString = Environment.GetEnvironmentVariable("RENTIFY_TEST_CONNECTION_STRING")
            ?? throw new InvalidOperationException("The dedicated SQL Server test connection is unavailable.");
        var connectionStringBuilder = new SqlConnectionStringBuilder(connectionString);
        if (!string.Equals(connectionStringBuilder.InitialCatalog, "Rentify_Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The rental concurrency test will only run against a database named Rentify_Test.");
        }

        var options = new DbContextOptionsBuilder<RentifyDbContext>()
            .UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "rentify_api"))
            .Options;
        var suffix = Guid.NewGuid().ToString("N");
        int renterId;
        int firstListingId;
        int secondListingId;

        await using (var setup = new RentifyDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
            var user = new LegacyUser
            {
                FullName = "Concurrency Test",
                Email = $"concurrency-{suffix}@example.test",
                PasswordHash = "not-used",
                Status = "active",
                JoinedDate = DateOnly.FromDateTime(DateTime.UtcNow),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            var firstListing = NewListing($"Concurrency first {suffix}");
            var secondListing = NewListing($"Concurrency second {suffix}");
            setup.Users.Add(user);
            setup.Listings.AddRange(firstListing, secondListing);
            await setup.SaveChangesAsync();
            renterId = user.Id;
            firstListingId = firstListing.Id;
            secondListingId = secondListing.Id;
        }

        var startDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        var request = new CreateRentalRequest(
            "gcash",
            [new CreateRentalItemRequest(firstListingId, startDate, startDate.AddDays(2))]);
        var renter = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, renterId.ToString())],
            authenticationType: "integration-test"));

        try
        {
            var outcomes = await Task.WhenAll(
                CreateWithNewContextAsync(options, renter, request),
                CreateWithNewContextAsync(options, renter, request));

            Assert.Equal(1, outcomes.Count(result => result == "created"));
            Assert.Equal(1, outcomes.Count(result => result == "conflict"));

            await using var verify = new RentifyDbContext(options);
            Assert.Equal(1, await verify.RentalBookings.CountAsync(
                booking => booking.ListingId == firstListingId));

            var multiItemRequest = new CreateRentalRequest("gcash",
            [
                new CreateRentalItemRequest(secondListingId, startDate, startDate.AddDays(2)),
                new CreateRentalItemRequest(firstListingId, startDate, startDate.AddDays(2))
            ]);
            await Assert.ThrowsAsync<RentalConflictException>(() =>
                new RentalService(verify).CreateAsync(renter, multiItemRequest, CancellationToken.None));

            Assert.Equal(0, await verify.RentalBookings.CountAsync(
                booking => booking.ListingId == secondListingId));
        }
        finally
        {
            await using var cleanup = new RentifyDbContext(options);
            await cleanup.RentalBookings
                .Where(booking => booking.RenterId == renterId)
                .ExecuteDeleteAsync();
            await cleanup.Listings
                .Where(listing => listing.Id == firstListingId || listing.Id == secondListingId)
                .ExecuteDeleteAsync();
            await cleanup.Users
                .Where(user => user.Id == renterId)
                .ExecuteDeleteAsync();
        }
    }

    private static async Task<string> CreateWithNewContextAsync(
        DbContextOptions<RentifyDbContext> options,
        ClaimsPrincipal renter,
        CreateRentalRequest request)
    {
        await using var db = new RentifyDbContext(options);
        try
        {
            await new RentalService(db).CreateAsync(renter, request, CancellationToken.None);
            return "created";
        }
        catch (RentalConflictException)
        {
            return "conflict";
        }
    }

    private static LegacyListing NewListing(string title) => new()
    {
        OwnerId = 0,
        Title = title,
        Price = 100m,
        PricePeriod = "day",
        IsActive = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };
}

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RENTIFY_TEST_CONNECTION_STRING")))
        {
            Skip = "Set RENTIFY_TEST_CONNECTION_STRING to the disposable Rentify_Test database.";
        }
    }
}
