using PLMS.Domain.Common;
using PLMS.Domain.Identity;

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
    UserId OwnerId,
    ObligationId ObligationId,
    ObligationOccurrenceId OccurrenceId,
    DueTrigger Trigger,
    decimal? LastKnownReading) : IDomainEvent
{
    public bool ReadingIsCurrent => Trigger == DueTrigger.UsageReading;
}

/// <summary>The "coming up" notice. It is only a Notification, not an Occurrence state.</summary>
public sealed record OccurrenceComingUp(
    UserId OwnerId,
    ObligationId ObligationId,
    ObligationOccurrenceId OccurrenceId,
    decimal Reading,
    decimal Threshold) : IDomainEvent;

public sealed record ObligationStopped(
    UserId OwnerId,
    ObligationId ObligationId,
    StopReason Reason,
    DateTimeOffset StoppedAt) : IDomainEvent;

public sealed record ObligationCancelled(
    UserId OwnerId,
    ObligationId ObligationId,
    DateTimeOffset CancelledAt) : IDomainEvent;
