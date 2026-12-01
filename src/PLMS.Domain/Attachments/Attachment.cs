using PLMS.Domain.Common;

namespace PLMS.Domain.Attachments;

/// <summary>Metadata for a stored file. The storage mechanism is not decided, so the key is opaque.</summary>
public sealed class Attachment : OwnedEntity
{
    private Attachment(Guid id, Guid ownerId, string fileName, string contentType, long sizeBytes, string storageKey)
        : base(id, ownerId)
    {
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        StorageKey = storageKey;
    }

    public string FileName { get; }

    public string ContentType { get; }

    public long SizeBytes { get; }

    public string StorageKey { get; }

    public static Attachment Create(
        Guid ownerId,
        string fileName,
        string contentType,
        long sizeBytes,
        string storageKey)
    {
        if (sizeBytes < 0)
        {
            throw new DomainException("An attachment size must not be negative.");
        }

        return new Attachment(
            Guid.CreateVersion7(),
            ownerId,
            Guard.NotBlank(fileName, nameof(fileName)),
            Guard.NotBlank(contentType, nameof(contentType)),
            sizeBytes,
            Guard.NotBlank(storageKey, nameof(storageKey)));
    }
}
