using PLMS.Domain.Common;

namespace PLMS.Domain.Obligations;

public enum DueTrigger
{
    UsageReading,
    Schedule,
}

public enum StopReason
{
    AssetRetired,
}

/// <summary>
/// A Notification must not present LastKnownReading as current unless ReadingIsCurrent is true.
/// </summary>
public sealed record OccurrenceBecameDue(
    Guid OwnerId,
    Guid ObligationId,
    Guid OccurrenceId,
    DueTrigger Trigger,
    decimal? LastKnownReading) : IDomainEvent
{
    public bool ReadingIsCurrent => Trigger == DueTrigger.UsageReading;
}

/// <summary>The "coming up" notice. It is only a Notification, not an Occurrence state.</summary>
public sealed record OccurrenceComingUp(
    Guid OwnerId,
    Guid ObligationId,
    Guid OccurrenceId,
    decimal Reading,
    decimal Threshold) : IDomainEvent;

public sealed record ObligationStopped(
    Guid OwnerId,
    Guid ObligationId,
    StopReason Reason,
    DateTimeOffset StoppedAt) : IDomainEvent;

public sealed record ObligationCancelled(
    Guid OwnerId,
    Guid ObligationId,
    DateTimeOffset CancelledAt) : IDomainEvent;
