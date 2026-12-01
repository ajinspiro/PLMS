using PLMS.Domain.Common;

namespace PLMS.Domain.Assets;

public enum AssetStatus
{
    Active,
    Retired,
}

public sealed class Asset : OwnedEntity
{
    private Asset(Guid id, Guid ownerId, string name, UsageMetric? usageMetric, DateTimeOffset createdAt)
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

    public static Asset Create(Guid ownerId, string name, UsageMetric? usageMetric, DateTimeOffset now) =>
        new(Guid.CreateVersion7(), ownerId, Guard.NotBlank(name, nameof(name)), usageMetric, now);

    /// <summary>
    /// Retirement is final. The AssetRetired event tells handlers to stop the Obligations
    /// and Reminders that reference this Asset.
    /// </summary>
    public void Retire(DateTimeOffset now)
    {
        if (Status == AssetStatus.Retired)
        {
            throw new DomainException("The Asset is already retired.");
        }

        Status = AssetStatus.Retired;
        RetiredAt = now;
        Raise(new AssetRetired(OwnerId, Id, now));
    }

    public UsageReading RecordReading(decimal value, DateTimeOffset recordedAt)
    {
        if (Status == AssetStatus.Retired)
        {
            throw new DomainException("A retired Asset does not accept UsageReadings.");
        }

        if (!HasUsageMetric)
        {
            throw new DomainException("The Asset has no usage metric.");
        }

        return new UsageReading(Guid.CreateVersion7(), OwnerId, Id, value, recordedAt);
    }
}
