namespace Rentify.Api.Contracts;

/// <summary>One direct message exchanged by the canonical Rentify Owner and a customer.</summary>
public sealed record MessageResponse(
    long Id,
    string Text,
    DateTimeOffset SentAt,
    bool IsMine,
    bool IsRead,
    string? AttachmentName,
    string? AttachmentUrl);

/// <summary>A conversation summary with its latest message and incoming unread count.</summary>
public sealed record MessageConversationResponse(
    int Id,
    string OtherParticipantName,
    string? LastMessage,
    DateTimeOffset LastMessageAt,
    int UnreadCount,
    bool OwnerOnline);

/// <summary>A conversation list and the total unread message count for the signed-in participant.</summary>
public sealed record MessageConversationsResponse(
    IReadOnlyList<MessageConversationResponse> Conversations,
    int UnreadCount);

/// <summary>A conversation and its messages, optionally filtered for polling.</summary>
public sealed record MessageConversationDetailsResponse(
    MessageConversationResponse Conversation,
    IReadOnlyList<MessageResponse> Messages);

/// <summary>Text payload for sending a direct message.</summary>
public sealed record SendMessageRequest(string? Text);

/// <summary>Response for an idempotent customer-initiated conversation request.</summary>
public sealed record StartConversationResponse(int Id);

/// <summary>Current canonical Owner online state.</summary>
public sealed record OwnerPresenceResponse(bool OwnerOnline, DateTimeOffset LastSeenAt);
