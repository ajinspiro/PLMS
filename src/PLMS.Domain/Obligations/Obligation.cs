using PLMS.Domain.Assets;
using PLMS.Domain.Common;

namespace PLMS.Domain.Obligations;

public enum ObligationStatus
{
    Active,
    Paused,

    /// <summary>Its Asset was retired. A stopped Obligation cannot be resumed.</summary>
    Stopped,

    Cancelled,

    /// <summary>A one-time Obligation whose only Occurrence is closed.</summary>
    Finished,
}

/// <summary>
/// A continuing responsibility. The Obligation owns the due-ness of its Occurrences.
/// The Notifications that result are created by handlers of the domain events.
/// </summary>
public sealed class Obligation : OwnedEntity
{
    private readonly List<ObligationOccurrence> _occurrences = [];

    private Obligation(
        Guid id,
        Guid ownerId,
        string title,
        Guid? assetId,
        ConditionCombination combination,
        Recurrence? recurrence,
        decimal? earlyWarningDistance,
        DateTimeOffset createdAt) : base(id, ownerId)
    {
        Title = title;
        AssetId = assetId;
        Combination = combination;
        Recurrence = recurrence;
        EarlyWarningDistance = earlyWarningDistance;
        CreatedAt = createdAt;
    }

    public string Title { get; }

    /// <summary>Optional. It never changes after creation.</summary>
    public Guid? AssetId { get; }

    /// <summary>How a time condition and a usage condition combine.</summary>
    public ConditionCombination Combination { get; }

    /// <summary>Null for a one-time Obligation.</summary>
    public Recurrence? Recurrence { get; }

    /// <summary>Usage distance before the threshold that triggers a "coming up" Notification.</summary>
    public decimal? EarlyWarningDistance { get; }

    public ObligationStatus Status { get; private set; } = ObligationStatus.Active;

    public StopReason? StopReason { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public IReadOnlyList<ObligationOccurrence> Occurrences => _occurrences;

    public static Obligation Create(
        Guid ownerId,
        string title,
        Asset? asset,
        DateOnly? firstDueDate,
        decimal? firstUsageThreshold,
        Recurrence? recurrence,
        ConditionCombination combination,
        decimal? earlyWarningDistance,
        DateTimeOffset now)
    {
        if (firstDueDate is null && firstUsageThreshold is null)
        {
            throw new DomainException("An Obligation needs a due date, a usage threshold, or both.");
        }

        if (asset is not null)
        {
            Guard.SameOwner(ownerId, asset.OwnerId, "The Asset");
            if (asset.Status != AssetStatus.Active)
            {
                throw new DomainException("The Asset is retired.");
            }
        }

        if (firstUsageThreshold is not null && (asset is null || !asset.HasUsageMetric))
        {
            throw new DomainException("A usage-based Obligation requires an Asset that has a usage metric.");
        }

        if (recurrence is not null
            && ((recurrence.TimeInterval is not null) != (firstDueDate is not null)
                || (recurrence.UsageInterval is not null) != (firstUsageThreshold is not null)))
        {
            throw new DomainException("The recurrence must match the conditions of the first Occurrence.");
        }

        if (earlyWarningDistance is { } distance)
        {
            if (firstUsageThreshold is null)
            {
                throw new DomainException("An early-warning distance requires a usage threshold.");
            }

            Guard.Positive(distance, nameof(earlyWarningDistance));
        }

        var obligation = new Obligation(
            Guid.CreateVersion7(),
            ownerId,
            Guard.NotBlank(title, nameof(title)),
            asset?.Id,
            combination,
            recurrence,
            earlyWarningDistance,
            now);

        obligation._occurrences.Add(new ObligationOccurrence(
            Guid.CreateVersion7(), ownerId, obligation.Id, firstDueDate, firstUsageThreshold, now));

        return obligation;
    }

    /// <summary>Evaluates open Occurrences when the user enters a UsageReading.</summary>
    public void EvaluateReading(UsageReading reading, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(reading);
        if (Status != ObligationStatus.Active || AssetId != reading.AssetId)
        {
            return;
        }

        Evaluate(today, reading.Value, DueTrigger.UsageReading);
    }

    /// <summary>Called by the scheduler. It evaluates time conditions with the last known reading.</summary>
    public void EvaluateDate(DateOnly today, decimal? lastKnownReading)
    {
        if (Status != ObligationStatus.Active)
        {
            return;
        }

        Evaluate(today, lastKnownReading, DueTrigger.Schedule);
    }

    public void CompleteOccurrence(Guid occurrenceId, DateOnly completedOn, decimal? reading, DateTimeOffset now)
    {
        EnsureActive();
        var occurrence = GetOccurrence(occurrenceId);
        if (occurrence.UsageThreshold is not null && reading is null)
        {
            throw new DomainException("Completing a usage-based Occurrence requires a usage reading.");
        }

        occurrence.Complete(completedOn, reading, now);

        var fromCompletion = Recurrence?.Anchor == AnchorMode.FromCompletion;
        ScheduleNext(
            fromCompletion ? completedOn : occurrence.DueDate,
            fromCompletion ? reading : occurrence.UsageThreshold,
            now);
    }

    // Open (13.2 #5): a skipped Occurrence advances the schedule from its own due date and threshold.
    public void SkipOccurrence(Guid occurrenceId, DateTimeOffset now)
    {
        EnsureActive();
        var occurrence = GetOccurrence(occurrenceId);
        occurrence.Skip(now);
        ScheduleNext(occurrence.DueDate, occurrence.UsageThreshold, now);
    }

    /// <summary>The user overrides the calculated due date of a scheduled Occurrence.</summary>
    public void RescheduleOccurrence(Guid occurrenceId, DateOnly newDueDate)
    {
        EnsureActive();
        GetOccurrence(occurrenceId).Reschedule(newDueDate);
    }

    public void MarkOccurrenceOverdue(Guid occurrenceId)
    {
        EnsureActive();
        GetOccurrence(occurrenceId).MarkOverdue();
    }

    // Open (13.2 #4): the effect of a pause on open Occurrences is not decided.
    public void Pause()
    {
        EnsureActive();
        Status = ObligationStatus.Paused;
    }

    public void Resume()
    {
        if (Status != ObligationStatus.Paused)
        {
            throw new DomainException("Only a paused Obligation can be resumed.");
        }

        Status = ObligationStatus.Active;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status is not (ObligationStatus.Active or ObligationStatus.Paused))
        {
            throw new DomainException($"A {Status} Obligation cannot be cancelled.");
        }

        Status = ObligationStatus.Cancelled;
        DiscardOpenOccurrences(now);
        Raise(new ObligationCancelled(OwnerId, Id, now));
    }

    /// <summary>
    /// Stops the Obligation and discards its open Occurrences. The ObligationStopped event
    /// tells handlers to cancel its pending Notifications. An ended Obligation is not changed.
    /// </summary>
    public void Stop(StopReason reason, DateTimeOffset now)
    {
        if (Status is not (ObligationStatus.Active or ObligationStatus.Paused))
        {
            return;
        }

        Status = ObligationStatus.Stopped;
        StopReason = reason;
        DiscardOpenOccurrences(now);
        Raise(new ObligationStopped(OwnerId, Id, reason, now));
    }

    private void Evaluate(DateOnly today, decimal? reading, DueTrigger trigger)
    {
        foreach (var occurrence in _occurrences.Where(o => o.Status == OccurrenceStatus.Scheduled))
        {
            var hasTime = occurrence.DueDate is not null;
            var hasUsage = occurrence.UsageThreshold is not null;
            var timeMet = occurrence.DueDate is { } due && today >= due;
            var usageMet = occurrence.UsageThreshold is { } threshold && reading >= threshold;

            var isDue = (hasTime, hasUsage) switch
            {
                (true, true) => Combination == ConditionCombination.Or ? timeMet || usageMet : timeMet && usageMet,
                (true, false) => timeMet,
                (false, true) => usageMet,
                _ => false,
            };

            if (isDue)
            {
                occurrence.MarkDue();
                Raise(new OccurrenceBecameDue(OwnerId, Id, occurrence.Id, trigger, reading));
                continue;
            }

            // With AND, "coming up" is sent only when usage is the last unmet condition.
            var usageIsLastUnmet = Combination == ConditionCombination.Or || !hasTime || timeMet;
            if (trigger == DueTrigger.UsageReading
                && usageIsLastUnmet
                && EarlyWarningDistance is { } distance
                && occurrence.UsageThreshold is { } usageThreshold
                && reading is { } current
                && current >= usageThreshold - distance
                && current < usageThreshold)
            {
                Raise(new OccurrenceComingUp(OwnerId, Id, occurrence.Id, current, usageThreshold));
            }
        }
    }

    private void ScheduleNext(DateOnly? dueBase, decimal? thresholdBase, DateTimeOffset now)
    {
        if (Recurrence is null)
        {
            Status = ObligationStatus.Finished;
            return;
        }

        DateOnly? nextDue = Recurrence.TimeInterval is { } timeInterval && dueBase is { } baseDate
            ? timeInterval.AddTo(baseDate)
            : null;

        decimal? nextThreshold = Recurrence.UsageInterval is { } usageInterval && thresholdBase is { } baseThreshold
            ? baseThreshold + usageInterval
            : null;

        _occurrences.Add(new ObligationOccurrence(
            Guid.CreateVersion7(), OwnerId, Id, nextDue, nextThreshold, now));
    }

    private void DiscardOpenOccurrences(DateTimeOffset now)
    {
        foreach (var occurrence in _occurrences.Where(o => o.IsOpen))
        {
            occurrence.Cancel(now);
        }
    }

    private void EnsureActive()
    {
        if (Status != ObligationStatus.Active)
        {
            throw new DomainException($"The Obligation is {Status}.");
        }
    }

    private ObligationOccurrence GetOccurrence(Guid occurrenceId) =>
        _occurrences.SingleOrDefault(o => o.Id == occurrenceId)
        ?? throw new DomainException("The Occurrence does not belong to this Obligation.");
}
