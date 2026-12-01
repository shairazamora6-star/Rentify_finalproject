using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rentify.Api.Contracts;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;
using Rentify.Api.Services;
using Xunit;

namespace Rentify.Api.Tests.Services;

public sealed class RentalServiceTests
{
    [Fact]
    public async Task CreateAsync_CalculatesAndRoundsEWalletCharges()
    {
        await using var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
        var service = new RentalService(db);
        var startDate = FutureStartDate();

        var rentals = await service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("gcash", [new CreateRentalItemRequest(5, startDate, startDate.AddDays(3))]),
            CancellationToken.None);

        var rental = Assert.Single(rentals);
        Assert.Equal(0.09m, rental.Subtotal);
        Assert.Equal(0.01m, rental.ServiceFee);
        Assert.Equal(0.01m, rental.DamageInsurance);
        Assert.Equal(0.11m, rental.Total);
    }

    [Fact]
    public async Task CreateAsync_CalculatesCodInsuranceWithoutServiceFee()
    {
        await using var factory = await CreateFactoryAsync(listingPrice: 0.05m);
        using var scope = factory.Services.CreateScope();
        var service = new RentalService(scope.ServiceProvider.GetRequiredService<RentifyDbContext>());
        var startDate = FutureStartDate();

        var rentals = await service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("cod", [new CreateRentalItemRequest(5, startDate, startDate.AddDays(2))]),
            CancellationToken.None);

        var rental = Assert.Single(rentals);
        Assert.Equal(0.10m, rental.Subtotal);
        Assert.Equal(0m, rental.ServiceFee);
        Assert.Equal(0.01m, rental.DamageInsurance);
        Assert.Equal(0.11m, rental.Total);
    }

    [Fact]
    public async Task CreateAsync_RejectsAnEndDateThatIsNotAfterTheStartDate()
    {
        await using var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var service = new RentalService(scope.ServiceProvider.GetRequiredService<RentifyDbContext>());
        var startDate = FutureStartDate();

        await Assert.ThrowsAsync<RentalValidationException>(() => service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("gcash", [new CreateRentalItemRequest(5, startDate, startDate)]),
            CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_RejectsUnsupportedPaymentMethods()
    {
        await using var factory = await CreateFactoryAsync();
        using var scope = factory.Services.CreateScope();
        var service = new RentalService(scope.ServiceProvider.GetRequiredService<RentifyDbContext>());
        var startDate = FutureStartDate();

        await Assert.ThrowsAsync<RentalValidationException>(() => service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("wire-transfer", [new CreateRentalItemRequest(5, startDate, startDate.AddDays(1))]),
            CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_RejectsAnOverlappingActiveBooking()
    {
        var startDate = FutureStartDate();
        await using var factory = await CreateFactoryAsync(context =>
            context.RentalBookings.Add(NewBooking(5, startDate.AddDays(1), startDate.AddDays(4), "active")));
        using var scope = factory.Services.CreateScope();
        var service = new RentalService(scope.ServiceProvider.GetRequiredService<RentifyDbContext>());

        await Assert.ThrowsAsync<RentalConflictException>(() => service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("gcash", [new CreateRentalItemRequest(5, startDate, startDate.AddDays(3))]),
            CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_AllowsAReservationStartingAtThePreviousCheckoutDate()
    {
        var startDate = FutureStartDate();
        await using var factory = await CreateFactoryAsync(context =>
            context.RentalBookings.Add(NewBooking(5, startDate.AddDays(-2), startDate, "active")));
        using var scope = factory.Services.CreateScope();
        var service = new RentalService(scope.ServiceProvider.GetRequiredService<RentifyDbContext>());

        var rentals = await service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("gcash", [new CreateRentalItemRequest(5, startDate, startDate.AddDays(2))]),
            CancellationToken.None);

        Assert.Single(rentals);
    }

    [Fact]
    public async Task CreateAsync_DoesNotPersistAnyItemWhenAnotherItemIsUnavailable()
    {
        var startDate = FutureStartDate();
        await using var factory = await CreateFactoryAsync(context =>
        {
            context.Listings.Add(NewListing(6, 12m));
            context.RentalBookings.Add(NewBooking(5, startDate, startDate.AddDays(2), "submitted"));
        });
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
        var service = new RentalService(db);

        await Assert.ThrowsAsync<RentalConflictException>(() => service.CreateAsync(
            CustomerPrincipal(4),
            new CreateRentalRequest("gcash",
            [
                new CreateRentalItemRequest(6, startDate, startDate.AddDays(2)),
                new CreateRentalItemRequest(5, startDate, startDate.AddDays(2))
            ]),
            CancellationToken.None));

        Assert.Equal(1, await db.RentalBookings.CountAsync());
    }

    private static async Task<ApiFactory> CreateFactoryAsync(
        Action<RentifyDbContext>? seedExtra = null,
        decimal listingPrice = 0.03m)
    {
        var factory = new ApiFactory();
        await factory.SeedAsync(context =>
        {
            context.Users.Add(NewUser(4));
            context.Listings.Add(NewListing(5, listingPrice));
            seedExtra?.Invoke(context);
        });
        return factory;
    }

    private static DateOnly FutureStartDate() =>
        DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);

    private static ClaimsPrincipal CustomerPrincipal(int userId) =>
        new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
            authenticationType: "test"));

    private static LegacyUser NewUser(int id) => new()
    {
        Id = id,
        FullName = "Test Customer",
        Email = "customer@example.test",
        PasswordHash = "not-used",
        Status = "active",
        JoinedDate = new DateOnly(2024, 1, 1),
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    private static LegacyListing NewListing(int id, decimal price) => new()
    {
        Id = id,
        OwnerId = 12,
        Title = "Camera",
        Price = price,
        PricePeriod = "day",
        IsActive = true,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    private static RentalBooking NewBooking(int listingId, DateOnly startDate, DateOnly endDate, string status) => new()
    {
        RenterId = 4,
        ListingId = listingId,
        StartDate = startDate,
        EndDate = endDate,
        Status = status,
        PaymentMethod = "gcash",
        Subtotal = 1m,
        ServiceFee = 0.1m,
        DamageInsurance = 0.08m,
        Total = 1.18m,
        CreatedAt = DateTime.UtcNow
    };
}
