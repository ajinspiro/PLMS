using PLMS.Domain.Common;

namespace PLMS.Domain.Notifications;

public enum NotificationStatus
{
    Pending,
    Sent,
    RetryScheduled,
    Failed,
    Cancelled,
}

public enum NotificationSourceKind
{
    Standalone,
    Reminder,
    Obligation,
    Quest,
    Task,
}

public enum DeliveryOutcome
{
    Accepted,
    Failed,

    /// <summary>Open (13.5 #9): it is not clear whether the provider delivered the message.</summary>
    Ambiguous,
}

public sealed record NotificationSource(NotificationSourceKind Kind, Guid? SourceId)
{
    public static NotificationSource Standalone { get; } = new(NotificationSourceKind.Standalone, null);
}

public sealed record DeliveryAttempt(
    int Number,
    string Provider,
    DateTimeOffset AttemptedAt,
    DeliveryOutcome Outcome,
    string? Detail);

/// <summary>
/// One message for delivery. Delivery state is separate from the lifecycle of the object that caused it.
/// The delivery target is at-least-once, so each Notification carries a deduplication key.
/// </summary>
public sealed class Notification : OwnedEntity
{
    private readonly List<DeliveryAttempt> _attempts = [];

    private Notification(
        Guid id,
        Guid ownerId,
        NotificationSource source,
        string text,
        DateTimeOffset scheduledFor,
        string deduplicationKey) : base(id, ownerId)
    {
        Source = source;
        Text = text;
        ScheduledFor = scheduledFor;
        DeduplicationKey = deduplicationKey;
    }

    public NotificationSource Source { get; }

    public string Text { get; }

    /// <summary>The original scheduled time. Catch-up delivery after downtime does not change it.</summary>
    public DateTimeOffset ScheduledFor { get; }

    public string DeduplicationKey { get; }

    public NotificationStatus Status { get; private set; } = NotificationStatus.Pending;

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public IReadOnlyList<DeliveryAttempt> DeliveryAttempts => _attempts;

    public static Notification Create(
        Guid ownerId,
        NotificationSource source,
        string text,
        DateTimeOffset scheduledFor,
        string deduplicationKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new Notification(
            Guid.CreateVersion7(),
            ownerId,
            source,
            Guard.NotBlank(text, nameof(text)),
            scheduledFor,
            Guard.NotBlank(deduplicationKey, nameof(deduplicationKey)));
    }

    public bool IsDeliverable(DateTimeOffset now) => Status switch
    {
        NotificationStatus.Pending => ScheduledFor <= now,
        NotificationStatus.RetryScheduled => NextAttemptAt <= now,
        _ => false,
    };

    // Open (13.5 #3, #9): retry timing and the handling of an ambiguous outcome come from the caller.
    public void RecordAttempt(
        string provider,
        DeliveryOutcome outcome,
        DateTimeOffset attemptedAt,
        string? detail,
        DateTimeOffset? retryAt)
    {
        if (Status is not (NotificationStatus.Pending or NotificationStatus.RetryScheduled))
        {
            throw new DomainException($"A {Status} Notification cannot be delivered.");
        }

        _attempts.Add(new DeliveryAttempt(
            _attempts.Count + 1, Guard.NotBlank(provider, nameof(provider)), attemptedAt, outcome, detail));

        if (outcome == DeliveryOutcome.Accepted)
        {
            Status = NotificationStatus.Sent;
            NextAttemptAt = null;
        }
        else if (retryAt is null)
        {
            Status = NotificationStatus.Failed;
            NextAttemptAt = null;
        }
        else
        {
            Status = NotificationStatus.RetryScheduled;
            NextAttemptAt = retryAt;
        }
    }

    /// <summary>Discards a pending Notification. It is kept with a cancelled status and is not sent.</summary>
    public void Cancel()
    {
        if (Status is not (NotificationStatus.Pending or NotificationStatus.RetryScheduled))
        {
            throw new DomainException($"A {Status} Notification cannot be cancelled.");
        }

        Status = NotificationStatus.Cancelled;
        NextAttemptAt = null;
    }

    // Open (13.5 #1, #2): the caller chooses the time. The spec says "the following day".
    public Notification RemindAgain(DateTimeOffset scheduledFor) =>
        new(
            Guid.CreateVersion7(),
            OwnerId,
            Source,
            Text,
            scheduledFor,
            $"{DeduplicationKey}:again:{scheduledFor.UtcTicks}");
}
