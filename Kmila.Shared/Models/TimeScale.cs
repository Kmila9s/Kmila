namespace Kmila.Shared.Models;
/// <summary>
/// Represents the different time scales that can be used in the application.
/// </summary>
public enum TimeScale : int
{
    /// <summary>
    /// Microseconds
    /// </summary>
    US,
    /// <summary>
    /// Miliseconds
    /// </summary>
    MS,
    /// <summary>
    /// Nanoseconds
    /// </summary>
    NS,
    /// <summary>
    /// Seconds
    /// </summary>
    S,
    /// <summary>
    /// Minutes
    /// </summary>
    M,
    /// <summary>
    /// Hours
    /// </summary>
    H
}

/// <summary>Conversions of <see cref="TimeScale"/>.</summary>
public static class TimeScaleExtensions
{
    /// <summary>
    /// Femtoseconds in one unit of <paramref name="scale"/>: read from VHDL's own table of time units
    /// (<see cref="Interpreter.Models.PhysicalTime.UnitFs"/>, v3.2.6 A: one table of units).
    /// </summary>
    public static long FsPerUnit(this TimeScale scale) => Interpreter.Models.PhysicalTime.UnitFs[scale switch
    {
        TimeScale.US => "us",
        TimeScale.MS => "ms",
        TimeScale.S  => "sec",
        TimeScale.M  => "min",
        TimeScale.H  => "hr",
        _            => "ns",
    }];

    /// <summary>Nanoseconds in one unit of <paramref name="scale"/>.</summary>
    public static long NsPerUnit(this TimeScale scale) => scale.FsPerUnit() / Interpreter.Models.PhysicalTime.FsPerNs;

    /// <summary>The scale a UI, CLI or API names by its letters (<c>US</c>, <c>ms</c>, …); nanoseconds for any other text.</summary>
    public static TimeScale Parse(string? name) => name?.ToUpperInvariant() switch
    {
        "US" => TimeScale.US,
        "MS" => TimeScale.MS,
        "S"  => TimeScale.S,
        "M"  => TimeScale.M,
        "H"  => TimeScale.H,
        _    => TimeScale.NS,
    };
}