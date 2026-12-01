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
    private TimeInterval(int count, IntervalUnit unit)
    {
        Count = count;
        Unit = unit;
    }

    public int Count { get; }

    public IntervalUnit Unit { get; }

    // Open (spec 5.3, 13.2 #3): a month is 30 days and a year is 365 days.
    public static Result<TimeInterval> Create(int count, IntervalUnit unit)
    {
        if (count <= 0)
        {
            return Result<TimeInterval>.Failure(Guard.Positive(nameof(count)));
        }

        if (!Enum.IsDefined(unit))
        {
            return Result<TimeInterval>.Failure(Guard.Rule("interval.unknown_unit", "Unknown interval unit."));
        }

        return Result<TimeInterval>.Success(new TimeInterval(count, unit));
    }

    public Result<DateOnly> AddTo(DateOnly date)
    {
        var days = Unit switch
        {
            IntervalUnit.Day => (long)Count,
            IntervalUnit.Month => (long)Count * 30,
            IntervalUnit.Year => (long)Count * 365,
            _ => -1,
        };
        if (days < 0)
        {
            return Result<DateOnly>.Failure(Guard.Rule("interval.unknown_unit", "Unknown interval unit."));
        }

        if (days > int.MaxValue)
        {
            return Result<DateOnly>.Failure(
                Guard.Rule("interval.date_out_of_range", "The interval exceeds the supported date range."));
        }

        try
        {
            return Result<DateOnly>.Success(date.AddDays((int)days));
        }
        catch (ArgumentOutOfRangeException)
        {
            return Result<DateOnly>.Failure(
                Guard.Rule("interval.date_out_of_range", "The interval exceeds the supported date range."));
        }
    }
}

/// <summary>How an Obligation repeats. A time interval, a usage interval, or both.</summary>
public sealed record Recurrence
{
    private Recurrence(TimeInterval? timeInterval, decimal? usageInterval, AnchorMode anchor)
    {
        TimeInterval = timeInterval;
        UsageInterval = usageInterval;
        Anchor = anchor;
    }

    public TimeInterval? TimeInterval { get; }

    public decimal? UsageInterval { get; }

    public AnchorMode Anchor { get; }

    public static Result<Recurrence> Create(
        TimeInterval? timeInterval,
        decimal? usageInterval,
        AnchorMode anchor)
    {
        if (timeInterval is null && usageInterval is null)
        {
            return Result<Recurrence>.Failure(
                Guard.Rule("recurrence.interval_missing", "A recurrence needs a time interval, a usage interval, or both."));
        }

        if (timeInterval is { } interval
            && (interval.Count <= 0 || !Enum.IsDefined(interval.Unit)))
        {
            return Result<Recurrence>.Failure(
                Guard.Rule("recurrence.invalid_time_interval", "The time interval is not valid."));
        }

        if (usageInterval is <= 0)
        {
            return Result<Recurrence>.Failure(Guard.Positive(nameof(usageInterval)));
        }

        if (!Enum.IsDefined(anchor))
        {
            return Result<Recurrence>.Failure(Guard.Rule("recurrence.unknown_anchor", "Unknown recurrence anchor."));
        }

        return Result<Recurrence>.Success(new Recurrence(timeInterval, usageInterval, anchor));
    }
}
