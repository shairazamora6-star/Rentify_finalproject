using Microsoft.AspNetCore.Hosting;

namespace Rentify.Api.Services;

public sealed class LocalMessageAttachmentStore : IMessageAttachmentStore
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;
    private static readonly IReadOnlyDictionary<string, (string ContentType, byte[] Signature)> AllowedTypes =
        new Dictionary<string, (string, byte[])>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = ("image/jpeg", [0xff, 0xd8, 0xff]),
            [".jpeg"] = ("image/jpeg", [0xff, 0xd8, 0xff]),
            [".png"] = ("image/png", [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]),
            [".pdf"] = ("application/pdf", [0x25, 0x50, 0x44, 0x46, 0x2d])
        };

    private readonly string rootPath;

    public LocalMessageAttachmentStore(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var configuredPath = configuration["Messaging:AttachmentDirectory"];
        rootPath = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "message-attachments")
            : configuredPath);

        if (!string.IsNullOrWhiteSpace(environment.WebRootPath))
        {
            var webRoot = Path.GetFullPath(environment.WebRootPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (rootPath.Equals(webRoot, StringComparison.OrdinalIgnoreCase)
                || rootPath.StartsWith(
                    webRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase)
                || rootPath.StartsWith(
                    webRoot + Path.AltDirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Message attachment storage must be outside the public web root.");
            }
        }
    }

    public async Task<StoredMessageAttachment> SaveAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length <= 0 || file.Length > MaxFileSizeBytes)
        {
            throw new MessageValidationException("attachment", "Attachment must be between 1 byte and 5 MB.");
        }

        var extension = Path.GetExtension(file.FileName);
        if (!AllowedTypes.TryGetValue(extension, out var type))
        {
            throw new MessageValidationException("attachment", "Only PNG, JPEG, or PDF attachments are supported.");
        }

        byte[] content;
        await using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, cancellationToken);
            content = buffer.ToArray();
        }
        if (content.LongLength != file.Length)
        {
            throw new MessageValidationException("attachment", "Attachment upload length did not match its content.");
        }
        if (!HasSignature(content, type.Signature))
        {
            throw new MessageValidationException("attachment", "Attachment content does not match its allowed file type.");
        }

        var storageKey = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        Directory.CreateDirectory(rootPath);
        var path = GetPath(storageKey);
        try
        {
            await using var output = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous | FileOptions.WriteThrough);
            await output.WriteAsync(content, cancellationToken);
        }
        catch
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
            }
            throw;
        }

        var fileName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        fileName = new string(fileName.Where(character => !char.IsControl(character)).ToArray());
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"attachment{extension.ToLowerInvariant()}";
        }
        if (fileName.Length > 255)
        {
            fileName = fileName[^255..];
        }

        return new StoredMessageAttachment(storageKey, fileName, type.ContentType, content.LongLength);
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = GetPath(storageKey);
        Stream? stream = File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous)
            : null;
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var path = GetPath(storageKey);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        return Task.CompletedTask;
    }

    private string GetPath(string storageKey)
    {
        if (storageKey.Length is < 36 or > 40
            || storageKey.Contains("..", StringComparison.Ordinal)
            || storageKey.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || Path.GetFileName(storageKey) != storageKey)
        {
            throw new ArgumentException("Invalid attachment storage key.", nameof(storageKey));
        }
        var extension = Path.GetExtension(storageKey);
        if (!AllowedTypes.ContainsKey(extension))
        {
            throw new ArgumentException("Invalid attachment storage key.", nameof(storageKey));
        }
        return Path.Combine(rootPath, storageKey);
    }

    private static bool HasSignature(byte[] content, byte[] signature) =>
        content.Length >= signature.Length
        && content.AsSpan(0, signature.Length).SequenceEqual(signature);
}
