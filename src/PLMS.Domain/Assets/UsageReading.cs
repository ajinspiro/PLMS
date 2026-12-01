using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Assets;

public readonly record struct UsageReadingId
{
    private UsageReadingId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<UsageReadingId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<UsageReadingId>.Failure(Guard.EmptyKey(nameof(UsageReadingId)))
            : Result<UsageReadingId>.Success(new UsageReadingId(value));

    public static UsageReadingId New() => new(Guid.CreateVersion7());
}

/// <summary>A timestamped observation of an Asset's usage metric. It is not a maintenance event.</summary>
public sealed class UsageReading : OwnedEntity<UsageReadingId>
{
    internal UsageReading(UsageReadingId id, UserId ownerId, AssetId assetId, decimal value, DateTimeOffset recordedAt)
        : base(id, ownerId)
    {
        AssetId = assetId;
        Value = value;
        RecordedAt = recordedAt;
    }

    public AssetId AssetId { get; }

    public decimal Value { get; }

    public DateTimeOffset RecordedAt { get; }
}
