using PLMS.Domain.Common;

namespace PLMS.Domain.Reminders;

public enum ReminderRecurrence
{
    Once,
    Daily,
    Weekly,
    Monthly,
}

/// <summary>A Reminder has no conditions. Condition logic lives in Obligation.</summary>
public abstract record ReminderTrigger
{
    private protected ReminderTrigger(string timeZoneId, TimeOnly timeOfDay)
    {
        Guard.NotBlank(timeZoneId, nameof(timeZoneId));
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new DomainException($"The time zone '{timeZoneId}' is not valid.");
        }

        TimeZoneId = timeZoneId;
        TimeOfDay = timeOfDay;
    }

    // Open (13.4 #3): the time zone is stored per trigger until the time-zone rules are decided.
    public string TimeZoneId { get; }

    public TimeOnly TimeOfDay { get; }

    private protected TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    // Open (13.4 #4): a local time that falls in a daylight-saving gap moves forward one hour.
    private protected DateTimeOffset ToInstant(DateOnly date)
    {
        var zone = Zone;
        var local = date.ToDateTime(TimeOfDay, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            local = local.AddHours(1);
        }

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}

/// <summary>Fires at stated local times, for example every Sunday at 9 AM.</summary>
public sealed record TimeTrigger : ReminderTrigger
{
    private TimeTrigger(
        string timeZoneId,
        TimeOnly timeOfDay,
        ReminderRecurrence recurrence,
        DateOnly? date,
        DayOfWeek? dayOfWeek,
        int? dayOfMonth) : base(timeZoneId, timeOfDay)
    {
        Recurrence = recurrence;
        Date = date;
        DayOfWeek = dayOfWeek;
        DayOfMonth = dayOfMonth;
    }

    public ReminderRecurrence Recurrence { get; }

    public DateOnly? Date { get; }

    public DayOfWeek? DayOfWeek { get; }

    public int? DayOfMonth { get; }

    public static TimeTrigger Once(string timeZoneId, DateOnly date, TimeOnly timeOfDay) =>
        new(timeZoneId, timeOfDay, ReminderRecurrence.Once, date, null, null);

    public static TimeTrigger Daily(string timeZoneId, TimeOnly timeOfDay) =>
        new(timeZoneId, timeOfDay, ReminderRecurrence.Daily, null, null, null);

    public static TimeTrigger Weekly(string timeZoneId, DayOfWeek dayOfWeek, TimeOnly timeOfDay) =>
        new(timeZoneId, timeOfDay, ReminderRecurrence.Weekly, null, dayOfWeek, null);

    // Open (13.4 #5): days 29 to 31 are not supported.
    public static TimeTrigger Monthly(string timeZoneId, int dayOfMonth, TimeOnly timeOfDay)
    {
        if (dayOfMonth is < 1 or > 28)
        {
            throw new DomainException("The day of the month must be from 1 to 28.");
        }

        return new TimeTrigger(timeZoneId, timeOfDay, ReminderRecurrence.Monthly, null, null, dayOfMonth);
    }

    /// <summary>Every scheduled instant after <paramref name="after"/> and up to <paramref name="upTo"/>.</summary>
    public IEnumerable<DateTimeOffset> InstantsBetween(DateTimeOffset after, DateTimeOffset upTo)
    {
        var zone = Zone;
        var first = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).Date).AddDays(-1);
        var last = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(upTo, zone).Date).AddDays(1);

        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if (!Occurs(date))
            {
                continue;
            }

            var instant = ToInstant(date);
            if (instant > after && instant <= upTo)
            {
                yield return instant;
            }
        }
    }

    private bool Occurs(DateOnly date) => Recurrence switch
    {
        ReminderRecurrence.Once => date == Date,
        ReminderRecurrence.Daily => true,
        ReminderRecurrence.Weekly => date.DayOfWeek == DayOfWeek,
        ReminderRecurrence.Monthly => date.Day == DayOfMonth,
        _ => false,
    };
}

/// <summary>Fires at an offset before the due date of an Obligation Occurrence.</summary>
public sealed record OccurrenceRelativeTrigger : ReminderTrigger
{
    public OccurrenceRelativeTrigger(string timeZoneId, TimeOnly timeOfDay, int daysBefore)
        : base(timeZoneId, timeOfDay)
    {
        if (daysBefore < 0)
        {
            throw new DomainException("The offset must not be negative.");
        }

        DaysBefore = daysBefore;
    }

    public int DaysBefore { get; }

    public DateTimeOffset InstantFor(DateOnly dueDate) => ToInstant(dueDate.AddDays(-DaysBefore));
}
