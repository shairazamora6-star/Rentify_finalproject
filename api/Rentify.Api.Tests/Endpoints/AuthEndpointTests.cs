using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Rentify.Api.Data.Entities;
using Xunit;

namespace Rentify.Api.Tests.Endpoints;

public sealed class AuthEndpointTests
{
    [Fact]
    public async Task Register_ValidatesRequiredFields()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();
        var token = await GetCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register")
        {
            Content = JsonContent.Create(new { name = "", email = "", password = "" })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_CreatesAccountWithoutSigningIn()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var token = await GetCsrfTokenAsync(client);

        using var request = RegisterRequest("new@example.test", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain(
            response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [],
            cookie => cookie.Contains("Rentify.Session", StringComparison.OrdinalIgnoreCase));

        using var profile = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
    }

    [Fact]
    public async Task Register_RejectsAnExistingLegacyEmailWithoutCredential()
    {
        await using var factory = new ApiFactory();
        await factory.SeedAsync(context => context.Users.Add(NewUser(4, "legacy@example.test")));
        using var client = factory.CreateClient();
        var token = await GetCsrfTokenAsync(client);

        using var request = RegisterRequest("legacy@example.test", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_RejectsDuplicateNormalizedEmail()
    {
        await using var factory = new ApiFactory();
        await factory.SeedAsync(context =>
        {
            var user = NewUser(4, "customer@example.test");
            context.Users.Add(user);
            context.CustomerCredentials.Add(NewCredential(user.Id, user.Email, "password"));
        });
        using var client = factory.CreateClient();
        var token = await GetCsrfTokenAsync(client);

        using var request = RegisterRequest("CUSTOMER@example.test", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Login_SetsHttpOnlyCookieAndProfileDoesNotExposePasswordHash()
    {
        await using var factory = new ApiFactory();
        await SeedCustomerAsync(factory, "customer@example.test", "correct horse");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var token = await GetCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "customer@example.test", password = "correct horse" })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), value =>
            value.Contains("httponly", StringComparison.OrdinalIgnoreCase));

        using var profile = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        using var json = JsonDocument.Parse(await profile.Content.ReadAsStringAsync());
        var user = json.RootElement.GetProperty("user");
        Assert.Equal("customer@example.test", user.GetProperty("email").GetString());
        Assert.False(user.TryGetProperty("passwordHash", out _));
    }

    [Fact]
    public async Task Login_RejectsInvalidCredentials()
    {
        await using var factory = new ApiFactory();
        await SeedCustomerAsync(factory, "customer@example.test", "correct horse");
        using var client = factory.CreateClient();
        var token = await GetCsrfTokenAsync(client);

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "customer@example.test", password = "wrong" })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_RequiresAnAuthenticatedSession()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_ClearsAuthenticatedSession()
    {
        await using var factory = new ApiFactory();
        await SeedCustomerAsync(factory, "customer@example.test", "correct horse");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var token = await GetCsrfTokenAsync(client);
        using var login = await client.PostAsync("/api/auth/login", JsonContent.Create(
            new { email = "customer@example.test", password = "correct horse" }));
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);

        using var loginRequest = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "customer@example.test", password = "correct horse" })
        };
        loginRequest.Headers.Add("X-CSRF-TOKEN", token);
        using var authenticated = await client.SendAsync(loginRequest);
        Assert.Equal(HttpStatusCode.OK, authenticated.StatusCode);

        token = await GetCsrfTokenAsync(client);
        using var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(logout);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var profile = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, profile.StatusCode);
    }

    private static LegacyUser NewUser(int id, string email) => new()
    {
        Id = id,
        FullName = "Test Customer",
        Email = email,
        PasswordHash = "legacy-hash-not-used-for-authentication",
        Status = "active",
        JoinedDate = new DateOnly(2024, 1, 1),
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    private static CustomerCredential NewCredential(int userId, string email, string password)
    {
        var user = NewUser(userId, email);
        var hasher = new PasswordHasher<LegacyUser>();
        return new CustomerCredential
        {
            UserId = userId,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = hasher.HashPassword(user, password),
            CreatedAt = DateTime.UtcNow
        };
    }

    private static async Task SeedCustomerAsync(ApiFactory factory, string email, string password)
    {
        await factory.SeedAsync(context =>
        {
            var user = NewUser(4, email);
            context.Users.Add(user);
            context.CustomerCredentials.Add(NewCredential(user.Id, user.Email, password));
        });
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("token").GetString()!;
    }

    private static HttpRequestMessage RegisterRequest(string email, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/register")
        {
            Content = JsonContent.Create(new { name = "Customer", email, password = "secure password" })
        };
        request.Headers.Add("X-CSRF-TOKEN", token);
        return request;
    }
}
