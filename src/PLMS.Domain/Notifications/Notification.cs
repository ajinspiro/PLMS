using PLMS.Domain.Common;
using PLMS.Domain.Identity;
using PLMS.Domain.Obligations;
using PLMS.Domain.Quests;
using PLMS.Domain.Reminders;

namespace PLMS.Domain.Notifications;

public readonly record struct NotificationId
{
    private NotificationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<NotificationId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<NotificationId>.Failure(Guard.EmptyKey(nameof(NotificationId)))
            : Result<NotificationId>.Success(new NotificationId(value));

    public static NotificationId New() => new(Guid.CreateVersion7());
}

public enum NotificationStatus
{
    Pending,
    Sent,
    RetryScheduled,
    Failed,
    Cancelled,
}

public sealed record StandaloneNotificationSource;

public sealed record ReminderNotificationSource(ReminderId Id);

public sealed record ObligationNotificationSource(ObligationId Id);

public sealed record QuestNotificationSource(QuestId Id);

public sealed record TaskNotificationSource(TaskItemId Id);

public union NotificationSource(
    StandaloneNotificationSource,
    ReminderNotificationSource,
    ObligationNotificationSource,
    QuestNotificationSource,
    TaskNotificationSource);

public enum DeliveryOutcome
{
    Accepted,
    Failed,

    /// <summary>Open (13.5 #9): it is not clear whether the provider delivered the message.</summary>
    Ambiguous,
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
public sealed class Notification : OwnedEntity<NotificationId>
{
    private readonly List<DeliveryAttempt> _attempts = [];

    private Notification(
        NotificationId id,
        UserId ownerId,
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

    public static Result<Notification> Create(
        UserId ownerId,
        NotificationSource source,
        string? text,
        DateTimeOffset scheduledFor,
        string? deduplicationKey)
    {
        if (source.Value is null)
        {
            return Result<Notification>.Failure(
                Guard.Rule("notification.source_missing", "A Notification source is required."));
        }

        if (!Guard.IsValid(ownerId))
        {
            return Result<Notification>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (!Guard.TryNotBlank(text, out var normalizedText))
        {
            return Result<Notification>.Failure(Guard.Blank(nameof(text)));
        }

        if (!Guard.TryNotBlank(deduplicationKey, out var normalizedDeduplicationKey))
        {
            return Result<Notification>.Failure(Guard.Blank(nameof(deduplicationKey)));
        }

        return Result<Notification>.Success(new Notification(
            NotificationId.New(),
            ownerId,
            source,
            normalizedText,
            scheduledFor,
            normalizedDeduplicationKey));
    }

    public bool IsDeliverable(DateTimeOffset now) => Status switch
    {
        NotificationStatus.Pending => ScheduledFor <= now,
        NotificationStatus.RetryScheduled => NextAttemptAt <= now,
        _ => false,
    };

    // Open (13.5 #3, #9): retry timing and the handling of an ambiguous outcome come from the caller.
    public Result<Unit> RecordAttempt(
        string? provider,
        DeliveryOutcome outcome,
        DateTimeOffset attemptedAt,
        string? detail,
        DateTimeOffset? retryAt)
    {
        if (Status is not (NotificationStatus.Pending or NotificationStatus.RetryScheduled))
        {
            return Result<Unit>.Failure(
                Guard.Rule("notification.invalid_delivery_state", $"A {Status} Notification cannot be delivered."));
        }

        if (!Guard.TryNotBlank(provider, out var normalizedProvider))
        {
            return Result<Unit>.Failure(Guard.Blank(nameof(provider)));
        }

        _attempts.Add(new DeliveryAttempt(
            _attempts.Count + 1, normalizedProvider, attemptedAt, outcome, detail));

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

        return Result<Unit>.Success(new Unit());
    }

    /// <summary>Discards a pending Notification. It is kept with a cancelled status and is not sent.</summary>
    public Result<Unit> Cancel()
    {
        if (Status is not (NotificationStatus.Pending or NotificationStatus.RetryScheduled))
        {
            return Result<Unit>.Failure(
                Guard.Rule("notification.invalid_cancel_state", $"A {Status} Notification cannot be cancelled."));
        }

        Status = NotificationStatus.Cancelled;
        NextAttemptAt = null;
        return Result<Unit>.Success(new Unit());
    }

    // Open (13.5 #1, #2): the caller chooses the time. The spec says "the following day".
    public Notification RemindAgain(DateTimeOffset scheduledFor) =>
        new(
            NotificationId.New(),
            OwnerId,
            Source,
            Text,
            scheduledFor,
            $"{DeduplicationKey}:again:{scheduledFor.UtcTicks}");
}
