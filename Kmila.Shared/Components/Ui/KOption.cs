namespace Kmila.Shared.Components.Ui;

/// <summary>One choice of a <see cref="KSegmented{TValue}"/>: its value, visible label, optional icon and test id.</summary>
public sealed record KOption<TValue>(TValue Value, string Label, BlazorBootstrap.IconName? Icon = null, string? TestId = null);
