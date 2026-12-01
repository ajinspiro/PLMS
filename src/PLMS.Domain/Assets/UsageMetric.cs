using PLMS.Domain.Common;

namespace PLMS.Domain.Assets;

/// <summary>What an Asset's UsageReadings measure, for example an odometer in km.</summary>
public sealed record UsageMetric
{
    private UsageMetric(string name, string unit)
    {
        Name = name;
        Unit = unit;
    }

    public string Name { get; }

    public string Unit { get; }

    public static Result<UsageMetric> Create(string? name, string? unit)
    {
        if (!Guard.TryNotBlank(name, out var normalizedName))
        {
            return Result<UsageMetric>.Failure(Guard.Blank(nameof(name)));
        }

        if (!Guard.TryNotBlank(unit, out var normalizedUnit))
        {
            return Result<UsageMetric>.Failure(Guard.Blank(nameof(unit)));
        }

        return Result<UsageMetric>.Success(new UsageMetric(normalizedName, normalizedUnit));
    }
}
