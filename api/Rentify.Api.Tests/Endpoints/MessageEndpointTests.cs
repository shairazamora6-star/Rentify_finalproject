using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;
using Xunit;

namespace Rentify.Api.Tests.Endpoints;

public sealed class MessageEndpointTests
{
    [Fact]
    public async Task CustomerHasOneCanonicalOwnerThread_AndOwnerReplyUpdatesReadAndUnreadState()
    {
        await using var factory = new ApiFactory();
        await SeedParticipantsAsync(factory);
        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var csrf = await SignInAsync(customer, "/api/auth/login", "customer@example.test");

        using var created = await SendWithCsrfAsync(
            customer,
            HttpMethod.Post,
            "/api/messages/conversations",
            new { ownerId = 999, customerId = 999 },
            csrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var conversationId = createdJson.RootElement.GetProperty("id").GetInt32();

        using var repeat = await SendWithCsrfAsync(
            customer,
            HttpMethod.Post,
            "/api/messages/conversations",
            new { ownerId = 1000 },
            await GetCsrfTokenAsync(customer));
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        using var repeatJson = JsonDocument.Parse(await repeat.Content.ReadAsStringAsync());
        Assert.Equal(conversationId, repeatJson.RootElement.GetProperty("id").GetInt32());

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
            var conversation = await db.MessageConversations.SingleAsync();
            Assert.Equal(4, conversation.CustomerId);
            Assert.Equal(12, conversation.OwnerId);
        }

        using var customerSend = await SendWithCsrfAsync(
            customer,
            HttpMethod.Post,
            $"/api/messages/{conversationId}",
            new { text = "Hello, Rentify Owner." },
            await GetCsrfTokenAsync(customer));
        Assert.Equal(HttpStatusCode.Created, customerSend.StatusCode);

        using var owner = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInOwnerAsync(owner);
        using var ownerHeartbeat = await SendWithCsrfAsync(
            owner,
            HttpMethod.Post,
            "/api/messages/presence",
            null,
            await GetCsrfTokenAsync(owner));
        Assert.Equal(HttpStatusCode.OK, ownerHeartbeat.StatusCode);
        using var presenceJson = JsonDocument.Parse(await ownerHeartbeat.Content.ReadAsStringAsync());
        Assert.True(presenceJson.RootElement.GetProperty("ownerOnline").GetBoolean());
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
            var storedPresence = await db.OwnerPresences.SingleOrDefaultAsync(item => item.OwnerId == 12);
            Assert.NotNull(storedPresence);
            Assert.True(storedPresence.LastSeenAt >= DateTime.UtcNow.AddMinutes(-2), storedPresence.LastSeenAt.ToString("O"));
        }
        using var ownerUnread = await owner.GetAsync("/api/messages/unread-count");
        Assert.Equal(1, await ReadUnreadCountAsync(ownerUnread));

        using var ownerInbox = await owner.GetAsync("/api/messages");
        using var inboxJson = JsonDocument.Parse(await ownerInbox.Content.ReadAsStringAsync());
        var onlyConversation = Assert.Single(inboxJson.RootElement.GetProperty("conversations").EnumerateArray());
        Assert.Equal("Customer 4", onlyConversation.GetProperty("otherParticipantName").GetString());
        Assert.Equal(1, onlyConversation.GetProperty("unreadCount").GetInt32());

        using var ownerThread = await owner.GetAsync($"/api/messages/{conversationId}");
        Assert.Equal(HttpStatusCode.OK, ownerThread.StatusCode);
        using var ownerThreadJson = JsonDocument.Parse(await ownerThread.Content.ReadAsStringAsync());
        var customerMessage = Assert.Single(ownerThreadJson.RootElement.GetProperty("messages").EnumerateArray());
        Assert.False(customerMessage.GetProperty("isMine").GetBoolean());
        Assert.Equal("Hello, Rentify Owner.", customerMessage.GetProperty("text").GetString());
        using var ownerUnreadAfterRead = await owner.GetAsync("/api/messages/unread-count");
        Assert.Equal(0, await ReadUnreadCountAsync(ownerUnreadAfterRead));

        using var ownerSend = await SendWithCsrfAsync(
            owner,
            HttpMethod.Post,
            $"/api/messages/{conversationId}",
            new { text = "We are here to help." },
            await GetCsrfTokenAsync(owner));
        Assert.Equal(HttpStatusCode.Created, ownerSend.StatusCode);
        using var customerUnread = await customer.GetAsync("/api/messages/unread-count");
        Assert.Equal(1, await ReadUnreadCountAsync(customerUnread));

        using var customerThread = await customer.GetAsync($"/api/messages/{conversationId}?afterMessageId=1");
        using var threadJson = JsonDocument.Parse(await customerThread.Content.ReadAsStringAsync());
        var details = threadJson.RootElement.GetProperty("conversation");
        Assert.Equal("Rentify Owner", details.GetProperty("otherParticipantName").GetString());
        Assert.Equal("We are here to help.", details.GetProperty("lastMessage").GetString());
        Assert.True(details.GetProperty("ownerOnline").GetBoolean());
        var reply = Assert.Single(threadJson.RootElement.GetProperty("messages").EnumerateArray());
        Assert.False(reply.GetProperty("isMine").GetBoolean());
        Assert.Equal("We are here to help.", reply.GetProperty("text").GetString());
        using var customerUnreadAfterRead = await customer.GetAsync("/api/messages/unread-count");
        Assert.Equal(0, await ReadUnreadCountAsync(customerUnreadAfterRead));
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<RentifyDbContext>();
            var ownerPresence = await db.OwnerPresences.SingleAsync(item => item.OwnerId == 12);
            ownerPresence.LastSeenAt = DateTime.UtcNow.AddMinutes(-2);
            await db.SaveChangesAsync();
        }
        using var offlineSummary = await customer.GetAsync("/api/messages");
        using var offlineJson = JsonDocument.Parse(await offlineSummary.Content.ReadAsStringAsync());
        var offlineConversation = Assert.Single(offlineJson.RootElement.GetProperty("conversations").EnumerateArray());
        Assert.False(offlineConversation.GetProperty("ownerOnline").GetBoolean());
    }

    [Fact]
    public async Task ConversationAndAttachmentsArePrivateToTheCustomerAndCanonicalOwner()
    {
        await using var factory = new ApiFactory();
        await SeedParticipantsAsync(factory, includeOtherCustomer: true);
        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var csrf = await SignInAsync(customer, "/api/auth/login", "customer@example.test");
        using var created = await SendWithCsrfAsync(
            customer, HttpMethod.Post, "/api/messages/conversations", null, csrf);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = createdJson.RootElement.GetProperty("id").GetInt32();

        var fileBytes = Encoding.ASCII.GetBytes("%PDF-1.4\nprivate test attachment\n%%EOF");
        using var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent("Private document"), "text");
        var fileContent = new ByteArrayContent(fileBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        multipart.Add(fileContent, "attachment", "proof.pdf");
        using var uploadRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/messages/{id}")
        {
            Content = multipart
        };
        uploadRequest.Headers.Add("X-CSRF-TOKEN", await GetCsrfTokenAsync(customer));
        using var uploaded = await customer.SendAsync(uploadRequest);
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        using var uploadedJson = JsonDocument.Parse(await uploaded.Content.ReadAsStringAsync());
        var attachmentUrl = uploadedJson.RootElement.GetProperty("attachmentUrl").GetString()!;
        Assert.Equal("proof.pdf", uploadedJson.RootElement.GetProperty("attachmentName").GetString());

        using var owner = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInOwnerAsync(owner);
        using var ownerDownload = await owner.GetAsync(attachmentUrl);
        Assert.Equal(HttpStatusCode.OK, ownerDownload.StatusCode);
        Assert.Equal(fileBytes, await ownerDownload.Content.ReadAsByteArrayAsync());

        using var otherCustomer = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInAsync(otherCustomer, "/api/auth/login", "other@example.test");
        using var forbiddenThread = await otherCustomer.GetAsync($"/api/messages/{id}");
        Assert.Equal(HttpStatusCode.NotFound, forbiddenThread.StatusCode);
        using var forbiddenFile = await otherCustomer.GetAsync(attachmentUrl);
        Assert.Equal(HttpStatusCode.NotFound, forbiddenFile.StatusCode);
        using var noOtherConversations = await otherCustomer.GetAsync("/api/messages");
        using var otherInboxJson = JsonDocument.Parse(await noOtherConversations.Content.ReadAsStringAsync());
        Assert.Empty(otherInboxJson.RootElement.GetProperty("conversations").EnumerateArray());
    }

    [Fact]
    public async Task OwnerBootstrapIsBoundToOneConfiguredLegacyIdentity()
    {
        await using var factory = new ApiFactory();
        await SeedParticipantsAsync(factory, seedOwnerCredential: false);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        var csrf = await GetCsrfTokenAsync(client);
        using var wrongOwner = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            "/api/auth/owner/register",
            new { ownerId = 99, email = "owner@example.test", password = "owner password", bootstrapCode = "test-owner-bootstrap-random-code-32" },
            csrf);
        Assert.Equal(HttpStatusCode.Conflict, wrongOwner.StatusCode);

        using var wrongEmail = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            "/api/auth/owner/register",
            new { ownerId = 12, email = "other@example.test", password = "owner password", bootstrapCode = "test-owner-bootstrap-random-code-32" },
            await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.Conflict, wrongEmail.StatusCode);

        using var registered = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            "/api/auth/owner/register",
            new { ownerId = 12, email = "owner@example.test", password = "owner password", bootstrapCode = "test-owner-bootstrap-random-code-32" },
            await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        using var duplicate = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            "/api/auth/owner/register",
            new { ownerId = 12, email = "owner@example.test", password = "other password", bootstrapCode = "test-owner-bootstrap-random-code-32" },
            await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        using var login = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            "/api/auth/owner/login",
            new { email = "owner@example.test", password = "owner password" },
            await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var me = await client.GetAsync("/api/auth/me");
        using var meJson = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal("Owner", meJson.RootElement.GetProperty("role").GetString());
    }

    [Fact]
    public async Task MessageTextAndSelfMessagingAreValidated()
    {
        await using var selfFactory = new ApiFactory();
        await SeedParticipantsAsync(selfFactory, matchingOwnerAndCustomerEmail: true);
        using var selfClient = selfFactory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInAsync(selfClient, "/api/auth/login", "owner@example.test");
        using var selfStart = await SendWithCsrfAsync(
            selfClient, HttpMethod.Post, "/api/messages/conversations", null, await GetCsrfTokenAsync(selfClient));
        Assert.Equal(HttpStatusCode.BadRequest, selfStart.StatusCode);

        await using var factory = new ApiFactory();
        await SeedParticipantsAsync(factory);
        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInAsync(customer, "/api/auth/login", "customer@example.test");
        using var created = await SendWithCsrfAsync(
            customer, HttpMethod.Post, "/api/messages/conversations", null, await GetCsrfTokenAsync(customer));
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = json.RootElement.GetProperty("id").GetInt32();
        using var empty = await SendWithCsrfAsync(
            customer,
            HttpMethod.Post,
            $"/api/messages/{id}",
            new { text = " " },
            await GetCsrfTokenAsync(customer));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var tooLong = await SendWithCsrfAsync(
            customer,
            HttpMethod.Post,
            $"/api/messages/{id}",
            new { text = new string('x', 4001) },
            await GetCsrfTokenAsync(customer));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task WritesRequireCsrfAndCustomersCannotSetOwnerPresence()
    {
        await using var factory = new ApiFactory();
        await SeedParticipantsAsync(factory);
        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        await SignInAsync(customer, "/api/auth/login", "customer@example.test");
        using var noCsrf = await customer.PostAsJsonAsync("/api/messages/conversations", new { });
        Assert.Equal(HttpStatusCode.BadRequest, noCsrf.StatusCode);

        using var withCsrf = await SendWithCsrfAsync(
            customer, HttpMethod.Post, "/api/messages/presence", null, await GetCsrfTokenAsync(customer));
        Assert.Equal(HttpStatusCode.Unauthorized, withCsrf.StatusCode);
    }

    private static async Task SeedParticipantsAsync(
        ApiFactory factory,
        bool includeOtherCustomer = false,
        bool matchingOwnerAndCustomerEmail = false,
        bool seedOwnerCredential = true)
    {
        await factory.SeedAsync(db =>
        {
            AddCustomer(db, 4, matchingOwnerAndCustomerEmail ? "owner@example.test" : "customer@example.test");
            if (includeOtherCustomer)
            {
                AddCustomer(db, 8, "other@example.test");
            }
            var owner = new LegacyAdminUser
            {
                Id = 12,
                FullName = "Legacy account name",
                Email = "owner@example.test",
                AvatarUrl = null
            };
            db.AdminUsers.Add(owner);
            if (seedOwnerCredential)
            {
                db.OwnerCredentials.Add(new OwnerCredential
                {
                    OwnerId = owner.Id,
                    NormalizedEmail = owner.Email!.ToUpperInvariant(),
                    PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<LegacyAdminUser>()
                        .HashPassword(owner, "owner password"),
                    CreatedAt = DateTime.UtcNow
                });
            }
        });
    }

    private static void AddCustomer(RentifyDbContext db, int id, string email)
    {
        var user = new LegacyUser
        {
            Id = id,
            FullName = $"Customer {id}",
            Email = email,
            PasswordHash = "not-used",
            Status = "active",
            JoinedDate = new DateOnly(2024, 1, 1),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        db.CustomerCredentials.Add(new CustomerCredential
        {
            UserId = id,
            NormalizedEmail = email.ToUpperInvariant(),
            PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<LegacyUser>()
                .HashPassword(user, "correct horse"),
            CreatedAt = DateTime.UtcNow
        });
    }

    private static async Task<string> SignInAsync(HttpClient client, string path, string email)
    {
        using var response = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            path,
            new { email, password = "correct horse" },
            await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await GetCsrfTokenAsync(client);
    }

    private static async Task SignInOwnerAsync(HttpClient client)
    {
        using var login = await SendWithCsrfAsync(
            client,
            HttpMethod.Post,
            "/api/auth/owner/login",
            new { email = "owner@example.test", password = "owner password" },
            await GetCsrfTokenAsync(client));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendWithCsrfAsync(
        HttpClient client,
        HttpMethod method,
        string uri,
        object? body,
        string token)
    {
        using var request = new HttpRequestMessage(method, uri);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }
        request.Headers.Add("X-CSRF-TOKEN", token);
        return await client.SendAsync(request);
    }

    private static async Task<string> GetCsrfTokenAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("token").GetString()!;
    }

    private static async Task<int> ReadUnreadCountAsync(HttpResponseMessage response)
    {
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("unreadCount").GetInt32();
    }
}
