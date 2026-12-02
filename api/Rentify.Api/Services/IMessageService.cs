using System.Security.Claims;
using Rentify.Api.Contracts;

namespace Rentify.Api.Services;

public interface IMessageService
{
    Task<MessageConversationsResponse> GetConversationsAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken);

    Task<int> GetUnreadCountAsync(ClaimsPrincipal principal, CancellationToken cancellationToken);

    Task<MessageConversationDetailsResponse?> GetConversationAsync(
        ClaimsPrincipal principal,
        int conversationId,
        long? afterMessageId,
        CancellationToken cancellationToken);

    Task<(StartConversationResponse Conversation, bool Created)> StartConversationAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken);

    Task<MessageResponse?> SendAsync(
        ClaimsPrincipal principal,
        int conversationId,
        string? text,
        IFormFile? attachment,
        CancellationToken cancellationToken);

    Task<MessageAttachmentDownload?> GetAttachmentAsync(
        ClaimsPrincipal principal,
        int conversationId,
        long messageId,
        CancellationToken cancellationToken);

    Task<OwnerPresenceResponse> UpdateOwnerPresenceAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken);
}
