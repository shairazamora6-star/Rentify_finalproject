namespace Rentify.Api.Data.Entities;

public sealed class CustomerCredential
{
    public int UserId { get; set; }
    public string NormalizedEmail { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class OwnerCredential
{
    public int OwnerId { get; set; }
    public string NormalizedEmail { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public sealed class MessageConversation
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public int CustomerId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastMessageAt { get; set; }
}

public sealed class DirectMessage
{
    public long Id { get; set; }
    public int ConversationId { get; set; }
    public string SenderRole { get; set; } = "";
    public int? SenderCustomerId { get; set; }
    public int? SenderOwnerId { get; set; }
    public string Text { get; set; } = "";
    public DateTime SentAt { get; set; }
    public DateTime? ReadAt { get; set; }
    public string? AttachmentStorageKey { get; set; }
    public string? AttachmentFileName { get; set; }
    public string? AttachmentContentType { get; set; }
    public long? AttachmentSizeBytes { get; set; }
}

public sealed class OwnerPresence
{
    public int OwnerId { get; set; }
    public DateTime LastSeenAt { get; set; }
}
