using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Rentify.Api.Contracts;
using Rentify.Api.Services;

namespace Rentify.Api.Endpoints;

public static class MessageEndpoints
{
    private const long MaxRequestBytes = 6 * 1024 * 1024;
    private static readonly JsonSerializerOptions RequestJsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapMessageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/messages")
            .RequireAuthorization()
            .WithTags("Direct messages");
        group.MapGet("/", GetConversationsAsync)
            .WithName("GetMessageConversations")
            .WithSummary("Get conversations visible to the signed-in participant; customers see only their canonical Owner thread")
            .Produces<MessageConversationsResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
        group.MapGet("/unread-count", GetUnreadCountAsync)
            .WithName("GetMessageUnreadCount")
            .WithSummary("Get the signed-in participant's unread direct-message count")
            .Produces<MessageUnreadCountResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
        group.MapPost("/conversations", StartConversationAsync)
            .WithName("StartCanonicalMessageConversation")
            .WithSummary("Start or retrieve the customer's one conversation with Rentify Owner")
            .Produces<StartConversationResponse>(StatusCodes.Status201Created)
            .Produces<StartConversationResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status503ServiceUnavailable);
        group.MapPost("/presence", UpdateOwnerPresenceAsync)
            .WithName("UpdateCanonicalOwnerPresence")
            .WithSummary("Record a heartbeat for the configured canonical Owner session")
            .Produces<OwnerPresenceResponse>()
            .Produces(StatusCodes.Status401Unauthorized);
        group.MapGet("/{conversationId:int}", GetConversationAsync)
            .WithName("GetMessageConversation")
            .WithSummary("Read the private conversation and mark incoming messages as read")
            .Produces<MessageConversationDetailsResponse>()
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);
        group.MapPost("/{conversationId:int}", SendMessageAsync)
            .WithName("SendDirectMessage")
            .WithSummary("Send text and optionally a persisted JPEG, PNG, or PDF attachment")
            .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
            .Produces<MessageResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);
        group.MapGet("/{conversationId:int}/attachments/{messageId:long}", GetAttachmentAsync)
            .WithName("DownloadMessageAttachment")
            .WithSummary("Download an attachment after verifying conversation participation")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);
        return endpoints;
    }

    private static async Task<IResult> GetConversationsAsync(
        HttpContext httpContext,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        SetPrivateResponseHeaders(httpContext);
        try
        {
            return Results.Ok(await service.GetConversationsAsync(httpContext.User, cancellationToken));
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
    }

    private static async Task<IResult> GetUnreadCountAsync(
        HttpContext httpContext,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        SetPrivateResponseHeaders(httpContext);
        try
        {
            var count = await service.GetUnreadCountAsync(httpContext.User, cancellationToken);
            return Results.Ok(new MessageUnreadCountResponse(count));
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
    }

    private static async Task<IResult> StartConversationAsync(
        HttpContext httpContext,
        IAntiforgery antiforgery,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        try
        {
            var result = await service.StartConversationAsync(httpContext.User, cancellationToken);
            return result.Created
                ? Results.Created($"/api/messages/{result.Conversation.Id}", result.Conversation)
                : Results.Ok(result.Conversation);
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
        catch (MessageConfigurationException)
        {
            return Results.Problem(
                title: "Canonical Owner is not ready for messaging.",
                detail: "Configure and bootstrap the single canonical Owner account before creating conversations.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (MessageValidationException exception)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
        }
    }

    private static async Task<IResult> UpdateOwnerPresenceAsync(
        HttpContext httpContext,
        IAntiforgery antiforgery,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }
        try
        {
            return Results.Ok(await service.UpdateOwnerPresenceAsync(httpContext.User, cancellationToken));
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
    }

    private static async Task<IResult> GetConversationAsync(
        int conversationId,
        long? afterMessageId,
        HttpContext httpContext,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        SetPrivateResponseHeaders(httpContext);
        try
        {
            var conversation = await service.GetConversationAsync(
                httpContext.User,
                conversationId,
                afterMessageId,
                cancellationToken);
            return conversation is null ? Results.NotFound() : Results.Ok(conversation);
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
        catch (MessageValidationException exception)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
        }
    }

    private static async Task<IResult> SendMessageAsync(
        int conversationId,
        HttpContext httpContext,
        IAntiforgery antiforgery,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        SetPrivateResponseHeaders(httpContext);
        var csrfError = await ValidateAntiforgeryAsync(httpContext, antiforgery);
        if (csrfError is not null)
        {
            return csrfError;
        }

        try
        {
            if (httpContext.Request.ContentLength > MaxRequestBytes)
            {
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            }
            var (text, attachment) = await ReadMessageRequestAsync(httpContext.Request, cancellationToken);
            var message = await service.SendAsync(
                httpContext.User,
                conversationId,
                text,
                attachment,
                cancellationToken);
            return message is null
                ? Results.NotFound()
                : Results.Created($"/api/messages/{conversationId}", message);
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
        catch (MessageValidationException exception)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { [exception.Field] = [exception.Message] });
        }
        catch (JsonException)
        {
            return Results.BadRequest(new { error = "Message request must be valid JSON or multipart form data." });
        }
        catch (InvalidDataException)
        {
            return Results.BadRequest(new { error = "Message attachment form data is invalid or too large." });
        }
    }

    private static async Task<IResult> GetAttachmentAsync(
        int conversationId,
        long messageId,
        HttpContext httpContext,
        IMessageService service,
        CancellationToken cancellationToken)
    {
        try
        {
            var attachment = await service.GetAttachmentAsync(
                httpContext.User,
                conversationId,
                messageId,
                cancellationToken);
            return attachment is null
                ? Results.NotFound()
                : DownloadAttachment(httpContext, attachment);
        }
        catch (MessageAuthenticationException)
        {
            return Results.Unauthorized();
        }
    }

    private static IResult DownloadAttachment(
        HttpContext httpContext,
        MessageAttachmentDownload attachment)
    {
        SetPrivateResponseHeaders(httpContext);
        return Results.File(
            attachment.Content,
            attachment.ContentType,
            attachment.FileName,
            enableRangeProcessing: false);
    }

    private static void SetPrivateResponseHeaders(HttpContext httpContext)
    {
        httpContext.Response.Headers.CacheControl = "private, no-store";
        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
    }

    private static async Task<(string? Text, IFormFile? Attachment)> ReadMessageRequestAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(cancellationToken);
            if (form.Files.Count > 1)
            {
                throw new MessageValidationException("attachment", "Only one attachment is allowed per message.");
            }
            return (form["text"].FirstOrDefault(), form.Files.SingleOrDefault());
        }

        var body = await JsonSerializer.DeserializeAsync<SendMessageRequest>(
            request.Body,
            RequestJsonOptions,
            cancellationToken);
        return (body?.Text, null);
    }

    private static async Task<IResult?> ValidateAntiforgeryAsync(
        HttpContext httpContext,
        IAntiforgery antiforgery)
    {
        try
        {
            await antiforgery.ValidateRequestAsync(httpContext);
            return null;
        }
        catch (AntiforgeryValidationException)
        {
            return Results.BadRequest(new { error = "A valid antiforgery token is required." });
        }
    }
}

/// <summary>The current unread direct-message count for the signed-in participant.</summary>
public sealed record MessageUnreadCountResponse(int UnreadCount);
