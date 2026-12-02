namespace Rentify.Api.Services;

public interface IMessageAttachmentStore
{
    Task<StoredMessageAttachment> SaveAsync(IFormFile file, CancellationToken cancellationToken);
    Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken);
}

public sealed record StoredMessageAttachment(
    string StorageKey,
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record MessageAttachmentDownload(
    Stream Content,
    string FileName,
    string ContentType);
