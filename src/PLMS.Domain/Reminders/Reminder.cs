using PLMS.Domain.Common;
using PLMS.Domain.Assets;
using PLMS.Domain.Identity;
using PLMS.Domain.Notifications;
using PLMS.Domain.Obligations;
using PLMS.Domain.Quests;

namespace PLMS.Domain.Reminders;

public readonly record struct ReminderId
{
    private ReminderId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ReminderId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<ReminderId>.Failure(Guard.EmptyKey(nameof(ReminderId)))
            : Result<ReminderId>.Success(new ReminderId(value));

    public static ReminderId New() => new(Guid.CreateVersion7());
}

public sealed record ObligationReminderTarget(ObligationId Id);

public sealed record QuestReminderTarget(QuestId Id);

public sealed record TaskReminderTarget(TaskItemId Id);

public sealed record AssetReminderTarget(AssetId Id);

public union ReminderTarget(
    ObligationReminderTarget,
    QuestReminderTarget,
    TaskReminderTarget,
    AssetReminderTarget);

public enum ReminderStatus
{
    Active,
    Stopped,
}

public sealed record ReminderStopped(UserId OwnerId, ReminderId ReminderId, DateTimeOffset StoppedAt) : IDomainEvent;

/// <summary>
/// A schedule for Notifications. It can exist alone or be associated with another object.
/// A Reminder does not hold a pause or reset state.
/// </summary>
public sealed class Reminder : OwnedEntity<ReminderId>
{
    private Reminder(
        ReminderId id,
        UserId ownerId,
        string text,
        ReminderTrigger trigger,
        ReminderTarget? target,
        DateTimeOffset createdAt) : base(id, ownerId)
    {
        Text = text;
        Trigger = trigger;
        Target = target;
        CreatedAt = createdAt;
        GeneratedUpTo = createdAt;
    }

    public string Text { get; }

    public ReminderTrigger Trigger { get; }

    public ReminderTarget? Target { get; }

    public ReminderStatus Status { get; private set; } = ReminderStatus.Active;

    public DateTimeOffset CreatedAt { get; }

    /// <summary>The scheduled instants up to this time already became Notifications.</summary>
    public DateTimeOffset GeneratedUpTo { get; private set; }

    public static Result<Reminder> Create(
        UserId ownerId,
        string? text,
        ReminderTrigger? trigger,
        ReminderTarget? target,
        DateTimeOffset now)
    {
        if (!Guard.IsValid(ownerId))
        {
            return Result<Reminder>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (trigger is null)
        {
            return Result<Reminder>.Failure(Guard.Rule("reminder.trigger_missing", "A Reminder trigger is required."));
        }

        if (trigger is OccurrenceRelativeTrigger && target is not ObligationReminderTarget)
        {
            return Result<Reminder>.Failure(Guard.Rule(
                "reminder.obligation_target_required",
                "An Occurrence-relative Reminder must be associated with an Obligation."));
        }

        if (!Guard.TryNotBlank(text, out var normalizedText))
        {
            return Result<Reminder>.Failure(Guard.Blank(nameof(text)));
        }

        return Result<Reminder>.Success(
            new Reminder(ReminderId.New(), ownerId, normalizedText, trigger, target, now));
    }

    /// <summary>
    /// Creates a Notification for every scheduled instant since the last call. After downtime
    /// this returns every missed Notification, each with its original scheduled time.
    /// </summary>
    public Result<IReadOnlyList<Notification>> GenerateDueNotifications(DateTimeOffset now)
    {
        if (Status != ReminderStatus.Active || Trigger is not TimeTrigger trigger)
        {
            return Result<IReadOnlyList<Notification>>.Success([]);
        }

        var instantsResult = trigger.InstantsBetween(GeneratedUpTo, now);
        if (instantsResult is DomainError instantsError)
        {
            return Result<IReadOnlyList<Notification>>.Failure(instantsError);
        }

        if (instantsResult is not IReadOnlyList<DateTimeOffset> instants)
        {
            return Result<IReadOnlyList<Notification>>.Failure(
                Guard.Rule("reminder.invalid_schedule", "Could not calculate the scheduled instants."));
        }

        var notifications = new List<Notification>();
        foreach (var instant in instants)
        {
            var result = Notification.Create(
                OwnerId,
                new ReminderNotificationSource(Id),
                Text,
                instant,
                $"reminder:{Id}:{instant.UtcTicks}");
            if (result is DomainError error)
            {
                return Result<IReadOnlyList<Notification>>.Failure(error);
            }

            if (result is Notification notification)
            {
                notifications.Add(notification);
            }
        }

        GeneratedUpTo = now;
        return Result<IReadOnlyList<Notification>>.Success(notifications);
    }

    // Open (10.4): whether this applies to every Occurrence of the Obligation is not decided.
    public Result<Notification> ScheduleForOccurrence(ObligationOccurrenceId occurrenceId, DateOnly dueDate)
    {
        if (Status != ReminderStatus.Active)
        {
            return Result<Notification>.Failure(Guard.Rule("reminder.stopped", "The Reminder is stopped."));
        }

        if (Trigger is not OccurrenceRelativeTrigger trigger)
        {
            return Result<Notification>.Failure(Guard.Rule(
                "reminder.occurrence_trigger_required",
                "Only an Occurrence-relative Reminder can schedule for an Occurrence."));
        }

        var instantResult = trigger.InstantFor(dueDate);
        if (instantResult is DomainError error)
        {
            return Result<Notification>.Failure(error);
        }

        if (instantResult is not DateTimeOffset instant)
        {
            return Result<Notification>.Failure(
                Guard.Rule("reminder.invalid_instant", "Could not calculate the scheduled instant."));
        }

        return Notification.Create(
            OwnerId,
            new ReminderNotificationSource(Id),
            Text,
            instant,
            $"reminder:{Id}:occurrence:{occurrenceId}:{instant.UtcTicks}");
    }

    /// <summary>A stopped Reminder cannot resume. Handlers cancel its pending Notifications.</summary>
    public void Stop(DateTimeOffset now)
    {
        if (Status == ReminderStatus.Stopped)
        {
            return;
        }

        Status = ReminderStatus.Stopped;
        Raise(new ReminderStopped(OwnerId, Id, now));
    }
}
