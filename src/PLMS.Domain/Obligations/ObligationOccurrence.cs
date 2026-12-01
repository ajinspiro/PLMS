using PLMS.Domain.Common;

namespace PLMS.Domain.Obligations;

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

public sealed class ObligationOccurrence : OwnedEntity
{
    internal ObligationOccurrence(
        Guid id,
        Guid ownerId,
        Guid obligationId,
        DateOnly? dueDate,
        decimal? usageThreshold,
        DateTimeOffset createdAt) : base(id, ownerId)
    {
        ObligationId = obligationId;
        DueDate = dueDate;
        UsageThreshold = usageThreshold;
        CreatedAt = createdAt;
    }

    public Guid ObligationId { get; }

    public DateOnly? DueDate { get; private set; }

    public decimal? UsageThreshold { get; }

    public OccurrenceStatus Status { get; private set; } = OccurrenceStatus.Scheduled;

    public DateTimeOffset CreatedAt { get; }

    public DateOnly? CompletedOn { get; private set; }

    public decimal? CompletionReading { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public bool IsOpen => Status is OccurrenceStatus.Scheduled or OccurrenceStatus.Due or OccurrenceStatus.Overdue;

    internal void MarkDue()
    {
        if (Status != OccurrenceStatus.Scheduled)
        {
            throw new DomainException($"A {Status} Occurrence cannot become Due.");
        }

        Status = OccurrenceStatus.Due;
    }

    // Open: the rule that makes a Due Occurrence Overdue is not decided.
    internal void MarkOverdue()
    {
        if (Status != OccurrenceStatus.Due)
        {
            throw new DomainException("Only a Due Occurrence can become Overdue.");
        }

        Status = OccurrenceStatus.Overdue;
    }

    internal void Complete(DateOnly completedOn, decimal? reading, DateTimeOffset now)
    {
        RequireOpen();
        Status = OccurrenceStatus.Completed;
        CompletedOn = completedOn;
        CompletionReading = reading;
        ClosedAt = now;
    }

    internal void Skip(DateTimeOffset now)
    {
        RequireOpen();
        Status = OccurrenceStatus.Skipped;
        ClosedAt = now;
    }

    /// <summary>Discards an open Occurrence. The Occurrence is kept with a cancelled status.</summary>
    internal void Cancel(DateTimeOffset now)
    {
        RequireOpen();
        Status = OccurrenceStatus.Cancelled;
        ClosedAt = now;
    }

    internal void Reschedule(DateOnly newDueDate)
    {
        if (Status != OccurrenceStatus.Scheduled || DueDate is null)
        {
            throw new DomainException("Only a scheduled, date-based Occurrence can be rescheduled.");
        }

        DueDate = newDueDate;
    }

    private void RequireOpen()
    {
        if (!IsOpen)
        {
            throw new DomainException($"A {Status} Occurrence is already closed.");
        }
    }
}
