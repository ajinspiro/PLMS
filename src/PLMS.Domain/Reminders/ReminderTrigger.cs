using PLMS.Domain.Common;

namespace PLMS.Domain.Reminders;

public sealed record OnceSchedule(DateOnly Date);

public sealed record DailySchedule;

public sealed record WeeklySchedule(DayOfWeek DayOfWeek);

public sealed record MonthlySchedule
{
    internal MonthlySchedule(int dayOfMonth) => DayOfMonth = dayOfMonth;

    public int DayOfMonth { get; }
}

public union TimeSchedule(OnceSchedule, DailySchedule, WeeklySchedule, MonthlySchedule);

/// <summary>A Reminder has no conditions. Condition logic lives in Obligation.</summary>
public abstract record ReminderTrigger
{
    private protected ReminderTrigger(string timeZoneId, TimeOnly timeOfDay)
    {
        TimeZoneId = timeZoneId;
        TimeOfDay = timeOfDay;
    }

    protected static Result<string> ValidateTimeZone(string? timeZoneId)
    {
        if (!Guard.TryNotBlank(timeZoneId, out var normalizedTimeZoneId))
        {
            return Result<string>.Failure(Guard.Blank(nameof(timeZoneId)));
        }

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(normalizedTimeZoneId);
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return Result<string>.Failure(Guard.Rule(
                "reminder.invalid_time_zone",
                $"The time zone '{normalizedTimeZoneId}' is not valid."));
        }

        return Result<string>.Success(normalizedTimeZoneId);
    }

    // Open (13.4 #3): the time zone is stored per trigger until the time-zone rules are decided.
    public string TimeZoneId { get; }

    public TimeOnly TimeOfDay { get; }

    private protected TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    // Open (13.4 #4): a local time that falls in a daylight-saving gap moves forward one hour.
    private protected Result<DateTimeOffset> ToInstant(DateOnly date)
    {
        var zone = Zone;
        var local = date.ToDateTime(TimeOfDay, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        try
        {
            return Result<DateTimeOffset>.Success(new DateTimeOffset(local, zone.GetUtcOffset(local)));
        }
        catch (ArgumentOutOfRangeException)
        {
            return Result<DateTimeOffset>.Failure(
                Guard.Rule("reminder.instant_out_of_range", "The scheduled instant is outside the supported range."));
        }
    }
}

/// <summary>Fires at stated local times, for example every Sunday at 9 AM.</summary>
public sealed record TimeTrigger : ReminderTrigger
{
    private TimeTrigger(
        string timeZoneId,
        TimeOnly timeOfDay,
        TimeSchedule schedule) : base(timeZoneId, timeOfDay)
    {
        Schedule = schedule;
    }

    public TimeSchedule Schedule { get; }

    public static Result<TimeTrigger> Once(string? timeZoneId, DateOnly date, TimeOnly timeOfDay)
    {
        var zoneResult = ValidateTimeZone(timeZoneId);
        if (zoneResult is string normalizedZoneId)
        {
            return Result<TimeTrigger>.Success(new TimeTrigger(normalizedZoneId, timeOfDay, new OnceSchedule(date)));
        }

        return zoneResult is DomainError error
            ? Result<TimeTrigger>.Failure(error)
            : Result<TimeTrigger>.Failure(Guard.Rule("reminder.invalid_time_zone", "The time zone is not valid."));
    }

    public static Result<TimeTrigger> Daily(string? timeZoneId, TimeOnly timeOfDay)
    {
        var zoneResult = ValidateTimeZone(timeZoneId);
        if (zoneResult is string normalizedZoneId)
        {
            return Result<TimeTrigger>.Success(new TimeTrigger(normalizedZoneId, timeOfDay, new DailySchedule()));
        }

        return zoneResult is DomainError error
            ? Result<TimeTrigger>.Failure(error)
            : Result<TimeTrigger>.Failure(Guard.Rule("reminder.invalid_time_zone", "The time zone is not valid."));
    }

    public static Result<TimeTrigger> Weekly(string? timeZoneId, DayOfWeek dayOfWeek, TimeOnly timeOfDay)
    {
        var zoneResult = ValidateTimeZone(timeZoneId);
        if (zoneResult is DomainError error)
        {
            return Result<TimeTrigger>.Failure(error);
        }

        if (zoneResult is not string normalizedZoneId)
        {
            return Result<TimeTrigger>.Failure(Guard.Rule("reminder.invalid_time_zone", "The time zone is not valid."));
        }

        if (!Enum.IsDefined(dayOfWeek))
        {
            return Result<TimeTrigger>.Failure(Guard.Rule("reminder.invalid_day", "The day of week is not valid."));
        }

        return Result<TimeTrigger>.Success(
            new TimeTrigger(normalizedZoneId, timeOfDay, new WeeklySchedule(dayOfWeek)));
    }

    // Open (13.4 #5): days 29 to 31 are not supported.
    public static Result<TimeTrigger> Monthly(string? timeZoneId, int dayOfMonth, TimeOnly timeOfDay)
    {
        if (dayOfMonth is < 1 or > 28)
        {
            return Result<TimeTrigger>.Failure(
                Guard.Rule("reminder.invalid_day_of_month", "The day of the month must be from 1 to 28."));
        }

        var zoneResult = ValidateTimeZone(timeZoneId);
        if (zoneResult is DomainError error)
        {
            return Result<TimeTrigger>.Failure(error);
        }

        if (zoneResult is not string normalizedZoneId)
        {
            return Result<TimeTrigger>.Failure(Guard.Rule("reminder.invalid_time_zone", "The time zone is not valid."));
        }

        return Result<TimeTrigger>.Success(
            new TimeTrigger(normalizedZoneId, timeOfDay, new MonthlySchedule(dayOfMonth)));
    }

    /// <summary>Every scheduled instant after <paramref name="after"/> and up to <paramref name="upTo"/>.</summary>
    public Result<IReadOnlyList<DateTimeOffset>> InstantsBetween(DateTimeOffset after, DateTimeOffset upTo)
    {
        var zone = Zone;
        var afterDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).Date).DayNumber;
        var upToDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(upTo, zone).Date).DayNumber;
        var first = Math.Max(DateOnly.MinValue.DayNumber, afterDate - 1);
        var last = Math.Min(DateOnly.MaxValue.DayNumber, upToDate + 1);
        var instants = new List<DateTimeOffset>();

        for (var dayNumber = first; dayNumber <= last; dayNumber++)
        {
            var date = DateOnly.FromDayNumber(dayNumber);
            if (!Occurs(date))
            {
                continue;
            }

            var instantResult = ToInstant(date);
            if (instantResult is DomainError error)
            {
                return Result<IReadOnlyList<DateTimeOffset>>.Failure(error);
            }

            if (instantResult is DateTimeOffset instant && instant > after && instant <= upTo)
            {
                instants.Add(instant);
            }
        }

        return Result<IReadOnlyList<DateTimeOffset>>.Success(instants);
    }

    private bool Occurs(DateOnly date) => Schedule switch
    {
        OnceSchedule once => date == once.Date,
        DailySchedule => true,
        WeeklySchedule weekly => date.DayOfWeek == weekly.DayOfWeek,
        MonthlySchedule monthly => date.Day == monthly.DayOfMonth,
    };
}

/// <summary>Fires at an offset before the due date of an Obligation Occurrence.</summary>
public sealed record OccurrenceRelativeTrigger : ReminderTrigger
{
    private OccurrenceRelativeTrigger(string timeZoneId, TimeOnly timeOfDay, int daysBefore)
        : base(timeZoneId, timeOfDay)
    {
        DaysBefore = daysBefore;
    }

    public int DaysBefore { get; }

    public static Result<OccurrenceRelativeTrigger> Create(
        string? timeZoneId,
        TimeOnly timeOfDay,
        int daysBefore)
    {
        if (daysBefore < 0)
        {
            return Result<OccurrenceRelativeTrigger>.Failure(
                Guard.Rule("reminder.negative_offset", "The offset must not be negative."));
        }

        var zoneResult = ValidateTimeZone(timeZoneId);
        if (zoneResult is DomainError error)
        {
            return Result<OccurrenceRelativeTrigger>.Failure(error);
        }

        if (zoneResult is not string normalizedZoneId)
        {
            return Result<OccurrenceRelativeTrigger>.Failure(
                Guard.Rule("reminder.invalid_time_zone", "The time zone is not valid."));
        }

        return Result<OccurrenceRelativeTrigger>.Success(
            new OccurrenceRelativeTrigger(normalizedZoneId, timeOfDay, daysBefore));
    }

    public Result<DateTimeOffset> InstantFor(DateOnly dueDate)
    {
        if (DaysBefore > dueDate.DayNumber)
        {
            return Result<DateTimeOffset>.Failure(
                Guard.Rule("reminder.date_out_of_range", "The reminder offset precedes the supported date range."));
        }

        return ToInstant(DateOnly.FromDayNumber(dueDate.DayNumber - DaysBefore));
    }
}
