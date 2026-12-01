using PLMS.Domain.Assets;
using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Obligations;

public readonly record struct ObligationId
{
    private ObligationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ObligationId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<ObligationId>.Failure(Guard.EmptyKey(nameof(ObligationId)))
            : Result<ObligationId>.Success(new ObligationId(value));

    public static ObligationId New() => new(Guid.CreateVersion7());
}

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
public sealed class Obligation : OwnedEntity<ObligationId>
{
    private sealed record NextSchedule(bool Finished, DateOnly? DueDate, decimal? UsageThreshold);

    private readonly List<ObligationOccurrence> _occurrences = [];

    private Obligation(
        ObligationId id,
        UserId ownerId,
        string title,
        AssetId? assetId,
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
    public AssetId? AssetId { get; }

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

    public static Result<Obligation> Create(
        UserId ownerId,
        string? title,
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
            return Result<Obligation>.Failure(Guard.Rule(
                "obligation.condition_missing",
                "An Obligation needs a due date, a usage threshold, or both."));
        }

        if (!Guard.IsValid(ownerId))
        {
            return Result<Obligation>.Failure(Guard.EmptyKey(nameof(ownerId)));
        }

        if (asset is not null)
        {
            if (!Guard.SameOwner(ownerId, asset.OwnerId))
            {
                return Result<Obligation>.Failure(Guard.OwnerMismatch("The Asset"));
            }

            if (asset.Status != AssetStatus.Active)
            {
                return Result<Obligation>.Failure(Guard.Rule("asset.retired", "The Asset is retired."));
            }
        }

        if (firstUsageThreshold is not null && (asset is null || !asset.HasUsageMetric))
        {
            return Result<Obligation>.Failure(Guard.Rule(
                "obligation.usage_asset_required",
                "A usage-based Obligation requires an Asset that has a usage metric."));
        }

        if (recurrence is not null
            && ((recurrence.TimeInterval is not null) != (firstDueDate is not null)
                || (recurrence.UsageInterval is not null) != (firstUsageThreshold is not null)))
        {
            return Result<Obligation>.Failure(Guard.Rule(
                "obligation.recurrence_mismatch",
                "The recurrence must match the conditions of the first Occurrence."));
        }

        if (earlyWarningDistance is { } distance)
        {
            if (firstUsageThreshold is null)
            {
                return Result<Obligation>.Failure(Guard.Rule(
                    "obligation.warning_requires_usage",
                    "An early-warning distance requires a usage threshold."));
            }

            if (distance <= 0)
            {
                return Result<Obligation>.Failure(Guard.Positive(nameof(earlyWarningDistance)));
            }
        }

        if (!Guard.TryNotBlank(title, out var normalizedTitle))
        {
            return Result<Obligation>.Failure(Guard.Blank(nameof(title)));
        }

        var obligation = new Obligation(
            ObligationId.New(),
            ownerId,
            normalizedTitle,
            asset?.Id,
            combination,
            recurrence,
            earlyWarningDistance,
            now);

        obligation._occurrences.Add(new ObligationOccurrence(
            ObligationOccurrenceId.New(), ownerId, obligation.Id, firstDueDate, firstUsageThreshold, now));

        return Result<Obligation>.Success(obligation);
    }

    /// <summary>Evaluates open Occurrences when the user enters a UsageReading.</summary>
    public Result<Unit> EvaluateReading(UsageReading? reading, DateOnly today)
    {
        if (reading is null)
        {
            return Result<Unit>.Failure(Guard.Rule("reading.missing", "A UsageReading is required."));
        }

        if (Status != ObligationStatus.Active || AssetId != reading.AssetId)
        {
            return Result<Unit>.Success(new Unit());
        }

        return Evaluate(today, reading.Value, DueTrigger.UsageReading);
    }

    /// <summary>Called by the scheduler. It evaluates time conditions with the last known reading.</summary>
    public Result<Unit> EvaluateDate(DateOnly today, decimal? lastKnownReading)
    {
        if (Status != ObligationStatus.Active)
        {
            return Result<Unit>.Success(new Unit());
        }

        return Evaluate(today, lastKnownReading, DueTrigger.Schedule);
    }

    public Result<Unit> CompleteOccurrence(ObligationOccurrenceId occurrenceId, DateOnly completedOn, decimal? reading, DateTimeOffset now)
    {
        if (Status != ObligationStatus.Active)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.not_active", $"The Obligation is {Status}."));
        }

        var occurrenceResult = GetOccurrence(occurrenceId);
        if (occurrenceResult is DomainError occurrenceError)
        {
            return Result<Unit>.Failure(occurrenceError);
        }

        if (occurrenceResult is not ObligationOccurrence occurrence)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.occurrence_missing", "The Occurrence was not found."));
        }
        if (occurrence.UsageThreshold is not null && reading is null)
        {
            return Result<Unit>.Failure(Guard.Rule(
                "occurrence.reading_required",
                "Completing a usage-based Occurrence requires a usage reading."));
        }

        var fromCompletion = Recurrence?.Anchor == AnchorMode.FromCompletion;
        var nextScheduleResult = PrepareNextSchedule(
            fromCompletion ? completedOn : occurrence.DueDate,
            fromCompletion ? reading : occurrence.UsageThreshold);
        if (nextScheduleResult is DomainError scheduleError)
        {
            return Result<Unit>.Failure(scheduleError);
        }

        if (nextScheduleResult is not NextSchedule nextSchedule)
        {
            return Result<Unit>.Failure(Guard.Rule("recurrence.invalid", "Could not calculate the next schedule."));
        }

        var completed = occurrence.Complete(completedOn, reading, now);
        if (completed is DomainError completionError)
        {
            return Result<Unit>.Failure(completionError);
        }

        CommitNextSchedule(nextSchedule, now);
        return Result<Unit>.Success(new Unit());
    }

    // Open (13.2 #5): a skipped Occurrence advances the schedule from its own due date and threshold.
    public Result<Unit> SkipOccurrence(ObligationOccurrenceId occurrenceId, DateTimeOffset now)
    {
        if (Status != ObligationStatus.Active)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.not_active", $"The Obligation is {Status}."));
        }

        var occurrenceResult = GetOccurrence(occurrenceId);
        if (occurrenceResult is DomainError occurrenceError)
        {
            return Result<Unit>.Failure(occurrenceError);
        }

        if (occurrenceResult is not ObligationOccurrence occurrence)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.occurrence_missing", "The Occurrence was not found."));
        }

        var nextScheduleResult = PrepareNextSchedule(occurrence.DueDate, occurrence.UsageThreshold);
        if (nextScheduleResult is DomainError scheduleError)
        {
            return Result<Unit>.Failure(scheduleError);
        }

        if (nextScheduleResult is not NextSchedule nextSchedule)
        {
            return Result<Unit>.Failure(Guard.Rule("recurrence.invalid", "Could not calculate the next schedule."));
        }

        var skipped = occurrence.Skip(now);
        if (skipped is DomainError skipError)
        {
            return Result<Unit>.Failure(skipError);
        }

        CommitNextSchedule(nextSchedule, now);
        return Result<Unit>.Success(new Unit());
    }

    /// <summary>The user overrides the calculated due date of a scheduled Occurrence.</summary>
    public Result<Unit> RescheduleOccurrence(ObligationOccurrenceId occurrenceId, DateOnly newDueDate)
    {
        if (Status != ObligationStatus.Active)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.not_active", $"The Obligation is {Status}."));
        }

        var occurrenceResult = GetOccurrence(occurrenceId);
        if (occurrenceResult is ObligationOccurrence occurrence)
        {
            return occurrence.Reschedule(newDueDate);
        }

        return occurrenceResult is DomainError error
            ? Result<Unit>.Failure(error)
            : Result<Unit>.Failure(Guard.Rule("obligation.occurrence_missing", "The Occurrence was not found."));
    }

    public Result<Unit> MarkOccurrenceOverdue(ObligationOccurrenceId occurrenceId)
    {
        if (Status != ObligationStatus.Active)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.not_active", $"The Obligation is {Status}."));
        }

        var occurrenceResult = GetOccurrence(occurrenceId);
        if (occurrenceResult is ObligationOccurrence occurrence)
        {
            return occurrence.MarkOverdue();
        }

        return occurrenceResult is DomainError error
            ? Result<Unit>.Failure(error)
            : Result<Unit>.Failure(Guard.Rule("obligation.occurrence_missing", "The Occurrence was not found."));
    }

    // Open (13.2 #4): the effect of a pause on open Occurrences is not decided.
    public Result<Unit> Pause()
    {
        if (Status != ObligationStatus.Active)
        {
            return Result<Unit>.Failure(Guard.Rule("obligation.not_active", $"The Obligation is {Status}."));
        }

        Status = ObligationStatus.Paused;
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> Resume()
    {
        if (Status != ObligationStatus.Paused)
        {
            return Result<Unit>.Failure(
                Guard.Rule("obligation.invalid_transition", "Only a paused Obligation can be resumed."));
        }

        Status = ObligationStatus.Active;
        return Result<Unit>.Success(new Unit());
    }

    public Result<Unit> Cancel(DateTimeOffset now)
    {
        if (Status is not (ObligationStatus.Active or ObligationStatus.Paused))
        {
            return Result<Unit>.Failure(
                Guard.Rule("obligation.invalid_transition", $"A {Status} Obligation cannot be cancelled."));
        }

        Status = ObligationStatus.Cancelled;
        var discardResult = DiscardOpenOccurrences(now);
        if (discardResult is DomainError error)
        {
            return Result<Unit>.Failure(error);
        }

        Raise(new ObligationCancelled(OwnerId, Id, now));
        return Result<Unit>.Success(new Unit());
    }

    /// <summary>
    /// Stops the Obligation and discards its open Occurrences. The ObligationStopped event
    /// tells handlers to cancel its pending Notifications. An ended Obligation is not changed.
    /// </summary>
    public Result<Unit> Stop(StopReason reason, DateTimeOffset now)
    {
        if (Status is not (ObligationStatus.Active or ObligationStatus.Paused))
        {
            return Result<Unit>.Success(new Unit());
        }

        Status = ObligationStatus.Stopped;
        StopReason = reason;
        var discardResult = DiscardOpenOccurrences(now);
        if (discardResult is DomainError error)
        {
            return Result<Unit>.Failure(error);
        }

        Raise(new ObligationStopped(OwnerId, Id, reason, now));
        return Result<Unit>.Success(new Unit());
    }

    private Result<Unit> Evaluate(DateOnly today, decimal? reading, DueTrigger trigger)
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
                var markDueResult = occurrence.MarkDue();
                if (markDueResult is DomainError error)
                {
                    return Result<Unit>.Failure(error);
                }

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

        return Result<Unit>.Success(new Unit());
    }

    private Result<NextSchedule> PrepareNextSchedule(DateOnly? dueBase, decimal? thresholdBase)
    {
        if (Recurrence is null)
        {
            return Result<NextSchedule>.Success(new NextSchedule(true, null, null));
        }

        DateOnly? nextDue = null;
        if (Recurrence.TimeInterval is { } timeInterval && dueBase is { } baseDate)
        {
            var nextDueResult = timeInterval.AddTo(baseDate);
            if (nextDueResult is DomainError error)
            {
                return Result<NextSchedule>.Failure(error);
            }

            if (nextDueResult is DateOnly nextDate)
            {
                nextDue = nextDate;
            }
            else
            {
                return Result<NextSchedule>.Failure(Guard.Rule("interval.invalid", "Could not calculate the next due date."));
            }
        }

        decimal? nextThreshold = null;
        if (Recurrence.UsageInterval is { } usageInterval && thresholdBase is { } baseThreshold)
        {
            try
            {
                nextThreshold = baseThreshold + usageInterval;
            }
            catch (OverflowException)
            {
                return Result<NextSchedule>.Failure(
                    Guard.Rule("obligation.threshold_out_of_range", "The next usage threshold is outside the supported range."));
            }
        }

        return Result<NextSchedule>.Success(new NextSchedule(false, nextDue, nextThreshold));
    }

    private void CommitNextSchedule(NextSchedule nextSchedule, DateTimeOffset now)
    {
        if (nextSchedule.Finished)
        {
            Status = ObligationStatus.Finished;
            return;
        }

        _occurrences.Add(new ObligationOccurrence(
            ObligationOccurrenceId.New(), OwnerId, Id, nextSchedule.DueDate, nextSchedule.UsageThreshold, now));
    }

    private Result<Unit> DiscardOpenOccurrences(DateTimeOffset now)
    {
        foreach (var occurrence in _occurrences.Where(o => o.IsOpen))
        {
            var cancelResult = occurrence.Cancel(now);
            if (cancelResult is DomainError error)
            {
                return Result<Unit>.Failure(error);
            }
        }

        return Result<Unit>.Success(new Unit());
    }

    private Result<ObligationOccurrence> GetOccurrence(ObligationOccurrenceId occurrenceId)
    {
        var occurrence = _occurrences.SingleOrDefault(o => o.Id == occurrenceId);
        return occurrence is null
            ? Result<ObligationOccurrence>.Failure(
                Guard.Rule("obligation.occurrence_missing", "The Occurrence does not belong to this Obligation."))
            : Result<ObligationOccurrence>.Success(occurrence);
    }
}
