using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Attachments;

public readonly record struct AttachmentId
{
    private AttachmentId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<AttachmentId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<AttachmentId>.Failure(Guard.EmptyKey(nameof(AttachmentId)))
            : Result<AttachmentId>.Success(new AttachmentId(value));

    public static AttachmentId New() => new(Guid.CreateVersion7());
}

/// <summary>Metadata for a stored file. The storage mechanism is not decided, so the key is opaque.</summary>
public sealed class Attachment : OwnedEntity<AttachmentId>
{
    private Attachment(AttachmentId id, UserId ownerId, string fileName, string contentType, long sizeBytes, string storageKey)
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

    public static Result<Attachment> Create(
        UserId ownerId,
        string? fileName,
        string? contentType,
        long sizeBytes,
        string? storageKey)
    {
        if (!Guard.IsValid(ownerId))
        {
            return Result<Attachment>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (sizeBytes < 0)
        {
            return Result<Attachment>.Failure(
                Guard.Rule("attachment.negative_size", "An attachment size must not be negative."));
        }

        if (!Guard.TryNotBlank(fileName, out var normalizedFileName))
        {
            return Result<Attachment>.Failure(Guard.Blank(nameof(fileName)));
        }

        if (!Guard.TryNotBlank(contentType, out var normalizedContentType))
        {
            return Result<Attachment>.Failure(Guard.Blank(nameof(contentType)));
        }

        if (!Guard.TryNotBlank(storageKey, out var normalizedStorageKey))
        {
            return Result<Attachment>.Failure(Guard.Blank(nameof(storageKey)));
        }

        return Result<Attachment>.Success(new Attachment(
            AttachmentId.New(),
            ownerId,
            normalizedFileName,
            normalizedContentType,
            sizeBytes,
            normalizedStorageKey));
    }
}
