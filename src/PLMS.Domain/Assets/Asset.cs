using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Assets;

public readonly record struct AssetId
{
    private AssetId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<AssetId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<AssetId>.Failure(Guard.EmptyKey(nameof(AssetId)))
            : Result<AssetId>.Success(new AssetId(value));

    public static AssetId New() => new(Guid.CreateVersion7());
}

public enum AssetStatus
{
    Active,
    Retired,
}

public sealed class Asset : OwnedEntity<AssetId>
{
    private Asset(AssetId id, UserId ownerId, string name, UsageMetric? usageMetric, DateTimeOffset createdAt)
        : base(id, ownerId)
    {
        Name = name;
        UsageMetric = usageMetric;
        CreatedAt = createdAt;
    }

    public string Name { get; }

    /// <summary>An Asset has zero or one usage metric. A TV or land has none.</summary>
    public UsageMetric? UsageMetric { get; }

    public AssetStatus Status { get; private set; } = AssetStatus.Active;

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? RetiredAt { get; private set; }

    public bool HasUsageMetric => UsageMetric is not null;

    public static Result<Asset> Create(UserId ownerId, string? name, UsageMetric? usageMetric, DateTimeOffset now)
    {
        if (!Guard.IsValid(ownerId))
        {
            return Result<Asset>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (!Guard.TryNotBlank(name, out var normalizedName))
        {
            return Result<Asset>.Failure(Guard.Blank(nameof(name)));
        }

        return Result<Asset>.Success(new Asset(AssetId.New(), ownerId, normalizedName, usageMetric, now));
    }

    /// <summary>
    /// Retirement is final. The AssetRetired event tells handlers to stop the Obligations
    /// and Reminders that reference this Asset.
    /// </summary>
    public Result<Unit> Retire(DateTimeOffset now)
    {
        if (Status == AssetStatus.Retired)
        {
            return Result<Unit>.Failure(Guard.Rule("asset.already_retired", "The Asset is already retired."));
        }

        Status = AssetStatus.Retired;
        RetiredAt = now;
        Raise(new AssetRetired(OwnerId, Id, now));
        return Result<Unit>.Success(new Unit());
    }

    public Result<UsageReading> RecordReading(decimal value, DateTimeOffset recordedAt)
    {
        if (Status == AssetStatus.Retired)
        {
            return Result<UsageReading>.Failure(
                Guard.Rule("asset.retired", "A retired Asset does not accept UsageReadings."));
        }

        if (!HasUsageMetric)
        {
            return Result<UsageReading>.Failure(
                Guard.Rule("asset.usage_metric_missing", "The Asset has no usage metric."));
        }

        return Result<UsageReading>.Success(new UsageReading(UsageReadingId.New(), OwnerId, Id, value, recordedAt));
    }
}
