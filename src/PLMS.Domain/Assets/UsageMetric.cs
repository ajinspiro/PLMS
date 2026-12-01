using PLMS.Domain.Common;

namespace PLMS.Domain.Assets;

/// <summary>What an Asset's UsageReadings measure, for example an odometer in km.</summary>
public sealed record UsageMetric
{
    public UsageMetric(string name, string unit)
    {
        Name = Guard.NotBlank(name, nameof(name));
        Unit = Guard.NotBlank(unit, nameof(unit));
    }

    public string Name { get; }

    public string Unit { get; }
}
