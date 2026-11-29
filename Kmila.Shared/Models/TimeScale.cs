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
    /// <summary>Nanoseconds in one unit of <paramref name="scale"/>.</summary>
    public static long NsPerUnit(this TimeScale scale) => scale switch
    {
        TimeScale.NS => 1L,
        TimeScale.US => 1_000L,
        TimeScale.MS => 1_000_000L,
        TimeScale.S  => 1_000_000_000L,
        TimeScale.M  => 60_000_000_000L,
        TimeScale.H  => 3_600_000_000_000L,
        _            => 1L,
    };
}