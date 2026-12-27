namespace Kmila.Shared.Components.Ui;

/// <summary>
/// One choice of a <see cref="KSegmented{TValue}"/>: its value, visible label, optional icon and test id. A
/// <paramref name="DisabledReason"/> shows the choice but keeps it from being picked, and says why (UI2-E2).
/// </summary>
public sealed record KOption<TValue>(TValue Value, string Label, BlazorBootstrap.IconName? Icon = null, string? TestId = null,
    string? DisabledReason = null)
{
    /// <summary>Whether the choice is on show but cannot be picked.</summary>
    public bool Disabled => DisabledReason is not null;
}
