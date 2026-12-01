using PLMS.Domain.Common;

namespace PLMS.Domain.Obligations;

public enum ConditionCombination
{
    Or,
    And,
}

public enum AnchorMode
{
    /// <summary>The next Occurrence follows the intended schedule. Late completion does not shift it.</summary>
    FixedSchedule,

    /// <summary>The next Occurrence follows the actual completion date and reading.</summary>
    FromCompletion,
}

public enum IntervalUnit
{
    Day,
    Month,
    Year,
}

public readonly record struct TimeInterval
{
    public TimeInterval(int count, IntervalUnit unit)
    {
        if (count <= 0)
        {
            throw new DomainException("An interval count must be greater than zero.");
        }

        Count = count;
        Unit = unit;
    }

    public int Count { get; }

    public IntervalUnit Unit { get; }

    // Open (spec 5.3, 13.2 #3): a month is 30 days and a year is 365 days.
    public DateOnly AddTo(DateOnly date) => Unit switch
    {
        IntervalUnit.Day => date.AddDays(Count),
        IntervalUnit.Month => date.AddDays(30 * Count),
        IntervalUnit.Year => date.AddDays(365 * Count),
        _ => throw new DomainException("Unknown interval unit."),
    };
}

/// <summary>How an Obligation repeats. A time interval, a usage interval, or both.</summary>
public sealed record Recurrence
{
    public Recurrence(TimeInterval? timeInterval, decimal? usageInterval, AnchorMode anchor)
    {
        if (timeInterval is null && usageInterval is null)
        {
            throw new DomainException("A recurrence needs a time interval, a usage interval, or both.");
        }

        if (usageInterval is { } usage)
        {
            Guard.Positive(usage, nameof(usageInterval));
        }

        TimeInterval = timeInterval;
        UsageInterval = usageInterval;
        Anchor = anchor;
    }

    public TimeInterval? TimeInterval { get; }

    public decimal? UsageInterval { get; }

    public AnchorMode Anchor { get; }
}
