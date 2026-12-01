using PLMS.Domain.Common;

namespace PLMS.Domain.Assets;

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
