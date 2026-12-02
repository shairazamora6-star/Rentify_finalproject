using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Rentify.Api.Contracts;
using Rentify.Api.Data;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Services;

public sealed class MessageService(
    RentifyDbContext db,
    IConfiguration configuration,
    IMessageAttachmentStore attachmentStore) : IMessageService
{
    private const string CustomerMessageRole = "Customer";
    private const string OwnerMessageRole = "Owner";
    private static readonly TimeSpan OwnerOnlineWindow = TimeSpan.FromSeconds(90);

    private int? CanonicalOwnerId =>
        int.TryParse(configuration["Messaging:CanonicalOwnerId"], out var ownerId) && ownerId > 0
            ? ownerId
            : null;

    public async Task<MessageConversationsResponse> GetConversationsAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        var conversationIds = await GetParticipantConversationsAsync(participant, cancellationToken);
        var summaries = await BuildSummariesAsync(conversationIds, participant, cancellationToken);
        return new MessageConversationsResponse(summaries, summaries.Sum(item => item.UnreadCount));
    }

    public async Task<int> GetUnreadCountAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        var conversationIds = await GetParticipantConversationsAsync(participant, cancellationToken);
        if (conversationIds.Count == 0)
        {
            return 0;
        }

        var incomingRole = participant.IsOwner ? CustomerMessageRole : OwnerMessageRole;
        return await db.DirectMessages.AsNoTracking().CountAsync(message =>
            conversationIds.Contains(message.ConversationId)
            && message.SenderRole == incomingRole
            && message.ReadAt == null, cancellationToken);
    }

    public async Task<MessageConversationDetailsResponse?> GetConversationAsync(
        ClaimsPrincipal principal,
        int conversationId,
        long? afterMessageId,
        CancellationToken cancellationToken)
    {
        if (conversationId <= 0 || (afterMessageId.HasValue && afterMessageId.Value < 0))
        {
            throw new MessageValidationException("conversationId", "Conversation and polling IDs must be positive.");
        }

        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        var conversation = await db.MessageConversations
            .SingleOrDefaultAsync(item => item.Id == conversationId, cancellationToken);
        if (conversation is null || !Owns(conversation, participant))
        {
            return null;
        }

        var incomingRole = participant.IsOwner ? CustomerMessageRole : OwnerMessageRole;
        var unreadMessages = await db.DirectMessages
            .Where(message => message.ConversationId == conversationId
                && message.SenderRole == incomingRole
                && message.ReadAt == null)
            .ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var message in unreadMessages)
        {
            message.ReadAt = now;
        }
        if (unreadMessages.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var summary = (await BuildSummariesAsync([conversationId], participant, cancellationToken)).Single();
        var query = db.DirectMessages.AsNoTracking()
            .Where(message => message.ConversationId == conversationId);
        if (afterMessageId.HasValue)
        {
            query = query.Where(message => message.Id > afterMessageId.Value);
        }
        var messages = await query.OrderBy(message => message.Id).ToListAsync(cancellationToken);
        return new MessageConversationDetailsResponse(
            summary,
            messages.Select(message => ToResponse(message, participant)).ToArray());
    }

    public async Task<(StartConversationResponse Conversation, bool Created)> StartConversationAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        if (participant.IsOwner)
        {
            throw new MessageAuthenticationException();
        }

        var ownerId = CanonicalOwnerId ?? throw new MessageConfigurationException();
        var owner = await db.AdminUsers.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == ownerId, cancellationToken)
            ?? throw new MessageConfigurationException();
        if (!await db.OwnerCredentials.AsNoTracking()
                .AnyAsync(item => item.OwnerId == ownerId, cancellationToken))
        {
            throw new MessageConfigurationException();
        }

        var customer = await db.Users.AsNoTracking()
            .SingleAsync(item => item.Id == participant.Id, cancellationToken);
        if (!string.IsNullOrWhiteSpace(owner.Email)
            && string.Equals(owner.Email.Trim(), customer.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new MessageValidationException("conversation", "You cannot start a conversation with your own account.");
        }

        var existing = await db.MessageConversations.AsNoTracking()
            .SingleOrDefaultAsync(item =>
                item.CustomerId == participant.Id && item.OwnerId == ownerId,
                cancellationToken);
        if (existing is not null)
        {
            return (new StartConversationResponse(existing.Id), false);
        }

        var now = DateTime.UtcNow;
        var conversation = new MessageConversation
        {
            OwnerId = ownerId,
            CustomerId = participant.Id,
            CreatedAt = now,
            LastMessageAt = now
        };
        db.MessageConversations.Add(conversation);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            var concurrent = await db.MessageConversations.AsNoTracking()
                .SingleOrDefaultAsync(item =>
                    item.CustomerId == participant.Id && item.OwnerId == ownerId,
                    cancellationToken);
            if (concurrent is not null)
            {
                return (new StartConversationResponse(concurrent.Id), false);
            }
            throw;
        }
        return (new StartConversationResponse(conversation.Id), true);
    }

    public async Task<MessageResponse?> SendAsync(
        ClaimsPrincipal principal,
        int conversationId,
        string? text,
        IFormFile? attachment,
        CancellationToken cancellationToken)
    {
        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        var conversation = await db.MessageConversations
            .SingleOrDefaultAsync(item => item.Id == conversationId, cancellationToken);
        if (conversation is null || !Owns(conversation, participant))
        {
            return null;
        }

        var normalizedText = text?.Trim();
        if (attachment is null && string.IsNullOrWhiteSpace(normalizedText))
        {
            throw new MessageValidationException("text", "Message text or an attachment is required.");
        }
        if (normalizedText is { Length: > 4000 }
            || (normalizedText?.Any(character => char.IsControl(character)
                && character is not '\r' and not '\n' and not '\t') ?? false))
        {
            throw new MessageValidationException("text", "Message text must be at most 4,000 characters and contain no control characters.");
        }

        var storedAttachment = attachment is null
            ? null
            : await attachmentStore.SaveAsync(attachment, cancellationToken);
        var now = DateTime.UtcNow;
        var message = new DirectMessage
        {
            ConversationId = conversation.Id,
            SenderRole = participant.IsOwner ? OwnerMessageRole : CustomerMessageRole,
            SenderOwnerId = participant.IsOwner ? participant.Id : null,
            SenderCustomerId = participant.IsOwner ? null : participant.Id,
            Text = normalizedText ?? "",
            SentAt = now,
            AttachmentStorageKey = storedAttachment?.StorageKey,
            AttachmentFileName = storedAttachment?.FileName,
            AttachmentContentType = storedAttachment?.ContentType,
            AttachmentSizeBytes = storedAttachment?.SizeBytes
        };
        conversation.LastMessageAt = now;
        db.DirectMessages.Add(message);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (storedAttachment is not null)
            {
                await attachmentStore.DeleteAsync(storedAttachment.StorageKey, CancellationToken.None);
            }
            throw;
        }
        return ToResponse(message, participant);
    }

    public async Task<MessageAttachmentDownload?> GetAttachmentAsync(
        ClaimsPrincipal principal,
        int conversationId,
        long messageId,
        CancellationToken cancellationToken)
    {
        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        var conversation = await db.MessageConversations.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == conversationId, cancellationToken);
        if (conversation is null || !Owns(conversation, participant))
        {
            return null;
        }

        var message = await db.DirectMessages.AsNoTracking().SingleOrDefaultAsync(item =>
            item.Id == messageId && item.ConversationId == conversationId, cancellationToken);
        if (message?.AttachmentStorageKey is null
            || message.AttachmentFileName is null
            || message.AttachmentContentType is null)
        {
            return null;
        }
        var stream = await attachmentStore.OpenReadAsync(message.AttachmentStorageKey, cancellationToken);
        return stream is null
            ? null
            : new MessageAttachmentDownload(stream, message.AttachmentFileName, message.AttachmentContentType);
    }

    public async Task<OwnerPresenceResponse> UpdateOwnerPresenceAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var participant = await GetParticipantAsync(principal, cancellationToken)
            ?? throw new MessageAuthenticationException();
        if (!participant.IsOwner)
        {
            throw new MessageAuthenticationException();
        }

        var now = DateTime.UtcNow;
        var presence = await db.OwnerPresences
            .SingleOrDefaultAsync(item => item.OwnerId == participant.Id, cancellationToken);
        if (presence is null)
        {
            db.OwnerPresences.Add(new OwnerPresence { OwnerId = participant.Id, LastSeenAt = now });
        }
        else
        {
            presence.LastSeenAt = now;
        }
        await db.SaveChangesAsync(cancellationToken);
        return new OwnerPresenceResponse(true, new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc)));
    }

    private async Task<Participant?> GetParticipantAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var role = principal.FindFirstValue(ClaimTypes.Role);
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) || id <= 0)
        {
            return null;
        }
        if (string.Equals(role, "Owner", StringComparison.Ordinal))
        {
            var isCanonicalOwner = CanonicalOwnerId == id
                && await db.AdminUsers.AsNoTracking().AnyAsync(item => item.Id == id, cancellationToken)
                && await db.OwnerCredentials.AsNoTracking().AnyAsync(item => item.OwnerId == id, cancellationToken);
            return isCanonicalOwner ? new Participant(id, true) : null;
        }
        if (string.Equals(role, "User", StringComparison.Ordinal)
            || string.Equals(role, CustomerMessageRole, StringComparison.Ordinal))
        {
            var isActiveCustomer = await db.Users.AsNoTracking()
                .AnyAsync(item => item.Id == id && item.Status == "active", cancellationToken);
            return isActiveCustomer ? new Participant(id, false) : null;
        }
        return null;
    }

    private async Task<List<int>> GetParticipantConversationsAsync(
        Participant participant,
        CancellationToken cancellationToken)
    {
        var canonicalOwnerId = CanonicalOwnerId;
        return await db.MessageConversations.AsNoTracking()
            .Where(item => participant.IsOwner
                ? item.OwnerId == canonicalOwnerId
                : item.CustomerId == participant.Id && item.OwnerId == canonicalOwnerId)
            .OrderByDescending(item => item.LastMessageAt)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<MessageConversationResponse>> BuildSummariesAsync(
        IReadOnlyList<int> conversationIds,
        Participant participant,
        CancellationToken cancellationToken)
    {
        if (conversationIds.Count == 0)
        {
            return [];
        }

        var conversations = await db.MessageConversations.AsNoTracking()
            .Where(item => conversationIds.Contains(item.Id))
            .OrderByDescending(item => item.LastMessageAt)
            .ToListAsync(cancellationToken);
        Dictionary<int, string> customerNames = [];
        if (participant.IsOwner)
        {
            var customerIds = conversations.Select(item => item.CustomerId).Distinct().ToArray();
            customerNames = await db.Users.AsNoTracking()
                .Where(item => customerIds.Contains(item.Id))
                .ToDictionaryAsync(item => item.Id, item => item.FullName, cancellationToken);
        }

        var messages = await db.DirectMessages.AsNoTracking()
            .Where(item => conversationIds.Contains(item.ConversationId))
            .OrderByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
        var latestMessages = messages
            .GroupBy(item => item.ConversationId)
            .ToDictionary(group => group.Key, group => group.First());
        var incomingRole = participant.IsOwner ? CustomerMessageRole : OwnerMessageRole;
        var unreadCounts = messages.Where(item =>
                item.SenderRole == incomingRole && item.ReadAt is null)
            .GroupBy(item => item.ConversationId)
            .ToDictionary(group => group.Key, group => group.Count());
        var ownerOnline = await GetOwnerOnlineStatusAsync(cancellationToken);

        return conversations.Select(conversation =>
        {
            latestMessages.TryGetValue(conversation.Id, out var latest);
            unreadCounts.TryGetValue(conversation.Id, out var unread);
            customerNames.TryGetValue(conversation.CustomerId, out var customerName);
            return new MessageConversationResponse(
                conversation.Id,
                participant.IsOwner ? customerName ?? "" : "Rentify Owner",
                string.IsNullOrEmpty(latest?.Text) ? latest?.AttachmentFileName : latest.Text,
                new DateTimeOffset(DateTime.SpecifyKind(conversation.LastMessageAt, DateTimeKind.Utc)),
                unread,
                ownerOnline);
        }).ToArray();
    }

    private async Task<bool> GetOwnerOnlineStatusAsync(CancellationToken cancellationToken)
    {
        if (CanonicalOwnerId is not int ownerId)
        {
            return false;
        }
        var presence = await db.OwnerPresences.AsNoTracking()
            .SingleOrDefaultAsync(item => item.OwnerId == ownerId, cancellationToken);
        return presence is not null && presence.LastSeenAt >= DateTime.UtcNow - OwnerOnlineWindow;
    }

    private static MessageResponse ToResponse(DirectMessage message, Participant participant) =>
        new(
            message.Id,
            message.Text,
            new DateTimeOffset(DateTime.SpecifyKind(message.SentAt, DateTimeKind.Utc)),
            participant.IsOwner
                ? message.SenderOwnerId == participant.Id
                : message.SenderCustomerId == participant.Id,
            message.ReadAt.HasValue,
            message.AttachmentFileName,
            message.AttachmentStorageKey is null
                ? null
                : $"/api/messages/{message.ConversationId}/attachments/{message.Id}");

    private bool Owns(MessageConversation conversation, Participant participant) =>
        participant.IsOwner
            ? conversation.OwnerId == participant.Id && CanonicalOwnerId == participant.Id
            : conversation.CustomerId == participant.Id && conversation.OwnerId == CanonicalOwnerId;

    private sealed record Participant(int Id, bool IsOwner);
}

public sealed class MessageAuthenticationException() : Exception;

public sealed class MessageConfigurationException() : Exception;

public sealed class MessageValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}
