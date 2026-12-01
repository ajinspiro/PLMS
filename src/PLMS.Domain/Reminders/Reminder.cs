using PLMS.Domain.Common;
using PLMS.Domain.Notifications;

namespace PLMS.Domain.Reminders;

public enum ReminderTargetKind
{
    Obligation,
    Quest,
    Task,
    Asset,
}

/// <summary>Open (10.4, 13.4 #1, #2): the supported kinds and the cardinality are not final.</summary>
public sealed record ReminderTarget(ReminderTargetKind Kind, Guid Id);

public enum ReminderStatus
{
    Active,
    Stopped,
}

public sealed record ReminderStopped(Guid OwnerId, Guid ReminderId, DateTimeOffset StoppedAt) : IDomainEvent;

/// <summary>
/// A schedule for Notifications. It can exist alone or be associated with another object.
/// A Reminder does not hold a pause or reset state.
/// </summary>
public sealed class Reminder : OwnedEntity
{
    private Reminder(
        Guid id,
        Guid ownerId,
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

    public static Reminder Create(
        Guid ownerId,
        string text,
        ReminderTrigger trigger,
        ReminderTarget? target,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        if (trigger is OccurrenceRelativeTrigger && target?.Kind != ReminderTargetKind.Obligation)
        {
            throw new DomainException("An Occurrence-relative Reminder must be associated with an Obligation.");
        }

        return new Reminder(Guid.CreateVersion7(), ownerId, Guard.NotBlank(text, nameof(text)), trigger, target, now);
    }

    /// <summary>
    /// Creates a Notification for every scheduled instant since the last call. After downtime
    /// this returns every missed Notification, each with its original scheduled time.
    /// </summary>
    public IReadOnlyList<Notification> GenerateDueNotifications(DateTimeOffset now)
    {
        if (Status != ReminderStatus.Active || Trigger is not TimeTrigger trigger)
        {
            return [];
        }

        var notifications = trigger
            .InstantsBetween(GeneratedUpTo, now)
            .Select(instant => Notification.Create(
                OwnerId,
                new NotificationSource(NotificationSourceKind.Reminder, Id),
                Text,
                instant,
                $"reminder:{Id}:{instant.UtcTicks}"))
            .ToList();

        GeneratedUpTo = now;
        return notifications;
    }

    // Open (10.4): whether this applies to every Occurrence of the Obligation is not decided.
    public Notification ScheduleForOccurrence(Guid occurrenceId, DateOnly dueDate)
    {
        if (Status != ReminderStatus.Active)
        {
            throw new DomainException("The Reminder is stopped.");
        }

        if (Trigger is not OccurrenceRelativeTrigger trigger)
        {
            throw new DomainException("Only an Occurrence-relative Reminder can schedule for an Occurrence.");
        }

        var instant = trigger.InstantFor(dueDate);
        return Notification.Create(
            OwnerId,
            new NotificationSource(NotificationSourceKind.Reminder, Id),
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
