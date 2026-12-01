using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;
using Xunit;

namespace Rentify.Api.Tests.Endpoints;

public sealed class RentalEndpointTests
{
    [Fact]
    public async Task PostRequiresAnAuthenticatedCustomer()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/rentals", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PostUsesServerPriceAndSessionOwnerAndGetReturnsOnlyThatCustomersRentals()
    {
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        await using var factory = new ApiFactory();
        await factory.SeedAsync(context =>
        {
            AddCustomer(context, 4, "customer@example.test");
            AddCustomer(context, 8, "other@example.test");
            context.Listings.Add(NewListing(5, 100m));
            context.RentalBookings.Add(new RentalBooking
            {
                RenterId = 8,
                ListingId = 5,
                StartDate = startDate.AddDays(20),
                EndDate = startDate.AddDays(22),
                Status = "submitted",
                PaymentMethod = "cod",
                Subtotal = 100m,
                ServiceFee = 0m,
                DamageInsurance = 5m,
                Total = 105m,
                CreatedAt = DateTime.UtcNow
            });
        });

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var token = await SignInAsync(client, "customer@example.test");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/rentals")
        {
            Content = JsonContent.Create(new
            {
                paymentMethod = "gcash",
                items = new[]
                {
                    new
                    {
                        itemId = 5,
                        startDate,
                        endDate = startDate.AddDays(3)
                    }
                },
                userId = 8,
                total = 0m
            })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var created = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var rental = Assert.Single(created.RootElement.GetProperty("rentals").EnumerateArray());
        Assert.Equal(300m, rental.GetProperty("subtotal").GetDecimal());
        Assert.Equal(30m, rental.GetProperty("serviceFee").GetDecimal());
        Assert.Equal(24m, rental.GetProperty("damageInsurance").GetDecimal());
        Assert.Equal(354m, rental.GetProperty("total").GetDecimal());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
        var bookings = await db.RentalBookings.OrderBy(booking => booking.Id).ToListAsync();
        Assert.Equal(2, bookings.Count);
        Assert.Equal(4, bookings[1].RenterId);
        Assert.Equal(354m, bookings[1].Total);

        using var history = await client.GetAsync("/api/rentals");
        Assert.Equal(HttpStatusCode.OK, history.StatusCode);
        using var historyJson = JsonDocument.Parse(await history.Content.ReadAsStringAsync());
        Assert.Single(historyJson.RootElement.GetProperty("rentals").EnumerateArray());
    }

    [Fact]
    public async Task PostRequiresAnAntiforgeryToken()
    {
        await using var factory = new ApiFactory();
        await factory.SeedAsync(context =>
        {
            AddCustomer(context, 4, "customer@example.test");
            context.Listings.Add(NewListing(5, 100m));
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInAsync(client, "customer@example.test");

        using var response = await client.PostAsJsonAsync("/api/rentals", new { paymentMethod = "gcash" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<string> SignInAsync(HttpClient client, string email)
    {
        var token = await GetCsrfTokenAsync(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email, password = "correct horse" })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await GetCsrfTokenAsync(client);
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("token").GetString()!;
    }

    private static void AddCustomer(RentifyDbContext context, int id, string email)
    {
        var user = new LegacyUser
        {
            Id = id,
            FullName = "Test Customer",
            Email = email,
            PasswordHash = "not-used",
            Status = "active",
            JoinedDate = new DateOnly(2024, 1, 1),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Users.Add(user);
        context.CustomerCredentials.Add(new CustomerCredential
        {
            UserId = id,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = new PasswordHasher<LegacyUser>().HashPassword(user, "correct horse"),
            CreatedAt = DateTime.UtcNow
        });
    }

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
}
