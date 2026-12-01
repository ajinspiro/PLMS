using PLMS.Domain.Common;
using PLMS.Domain.Identity;

namespace PLMS.Domain.Obligations;

public readonly record struct ObligationOccurrenceId
{
    private ObligationOccurrenceId(Guid value) => Value = value;

    public Guid Value { get; }

    public static Result<ObligationOccurrenceId> Create(Guid value) =>
        value == Guid.Empty
            ? Result<ObligationOccurrenceId>.Failure(Guard.EmptyKey(nameof(ObligationOccurrenceId)))
            : Result<ObligationOccurrenceId>.Success(new ObligationOccurrenceId(value));

    public static ObligationOccurrenceId New() => new(Guid.CreateVersion7());
}

// Open (spec 5.5, 13.2 #7): the full state machine is not final.
public enum OccurrenceStatus
{
    Scheduled,
    Due,
    Overdue,
    Completed,
    Skipped,
    Cancelled,
}

public sealed class ObligationOccurrence : OwnedEntity<ObligationOccurrenceId>
{
    internal ObligationOccurrence(
        ObligationOccurrenceId id,
        UserId ownerId,
        ObligationId obligationId,
        DateOnly? dueDate,
        decimal? usageThreshold,
        DateTimeOffset createdAt) : base(id, ownerId)
    {
        ObligationId = obligationId;
        DueDate = dueDate;
        UsageThreshold = usageThreshold;
        CreatedAt = createdAt;
    }

    public ObligationId ObligationId { get; }

    public DateOnly? DueDate { get; private set; }

    public decimal? UsageThreshold { get; }

    public OccurrenceStatus Status { get; private set; } = OccurrenceStatus.Scheduled;

    public DateTimeOffset CreatedAt { get; }

    public DateOnly? CompletedOn { get; private set; }

    public decimal? CompletionReading { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public bool IsOpen => Status is OccurrenceStatus.Scheduled or OccurrenceStatus.Due or OccurrenceStatus.Overdue;

    internal Result<Unit> MarkDue()
    {
        if (Status != OccurrenceStatus.Scheduled)
        {
            return Result<Unit>.Failure(
                Guard.Rule("occurrence.invalid_transition", $"A {Status} Occurrence cannot become Due."));
        }

        Status = OccurrenceStatus.Due;
        return Result<Unit>.Success(new Unit());
    }

    // Open: the rule that makes a Due Occurrence Overdue is not decided.
    internal Result<Unit> MarkOverdue()
    {
        if (Status != OccurrenceStatus.Due)
        {
            return Result<Unit>.Failure(
                Guard.Rule("occurrence.invalid_transition", "Only a Due Occurrence can become Overdue."));
        }

        Status = OccurrenceStatus.Overdue;
        return Result<Unit>.Success(new Unit());
    }

    internal Result<Unit> Complete(DateOnly completedOn, decimal? reading, DateTimeOffset now)
    {
        if (Status is not (OccurrenceStatus.Scheduled or OccurrenceStatus.Due or OccurrenceStatus.Overdue))
        {
            return Result<Unit>.Failure(
                Guard.Rule("occurrence.closed", $"A {Status} Occurrence is already closed."));
        }

        Status = OccurrenceStatus.Completed;
        CompletedOn = completedOn;
        CompletionReading = reading;
        ClosedAt = now;
        return Result<Unit>.Success(new Unit());
    }

    internal Result<Unit> Skip(DateTimeOffset now)
    {
        if (Status is not (OccurrenceStatus.Scheduled or OccurrenceStatus.Due or OccurrenceStatus.Overdue))
        {
            return Result<Unit>.Failure(
                Guard.Rule("occurrence.closed", $"A {Status} Occurrence is already closed."));
        }

        Status = OccurrenceStatus.Skipped;
        ClosedAt = now;
        return Result<Unit>.Success(new Unit());
    }

    /// <summary>Discards an open Occurrence. The Occurrence is kept with a cancelled status.</summary>
    internal Result<Unit> Cancel(DateTimeOffset now)
    {
        if (Status is not (OccurrenceStatus.Scheduled or OccurrenceStatus.Due or OccurrenceStatus.Overdue))
        {
            return Result<Unit>.Failure(
                Guard.Rule("occurrence.closed", $"A {Status} Occurrence is already closed."));
        }

        Status = OccurrenceStatus.Cancelled;
        ClosedAt = now;
        return Result<Unit>.Success(new Unit());
    }

    internal Result<Unit> Reschedule(DateOnly newDueDate)
    {
        if (Status != OccurrenceStatus.Scheduled || DueDate is null)
        {
            return Result<Unit>.Failure(
                Guard.Rule("occurrence.not_reschedulable", "Only a scheduled, date-based Occurrence can be rescheduled."));
        }

        DueDate = newDueDate;
        return Result<Unit>.Success(new Unit());
    }
}
