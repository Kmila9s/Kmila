namespace Kmila.Shared.Services.Flow;

/// <summary>
/// The control flow of a design as diagrams draw it (v3.2.4 F): one unit per design unit, its
/// concurrent statements and processes, and each process body as decisions, switches, loops and
/// steps. Language-neutral: built from the IR (<see cref="FlowModelBuilder"/>), drawn by
/// <see cref="PlantUmlFlowRenderer"/> and <see cref="MermaidFlowRenderer"/>.
/// </summary>
public sealed record FlowDiagram(IReadOnlyList<FlowUnit> Units);

/// <summary>A design unit: its entity, its body's name (<c>(arch)</c> when it has none) and its concurrent items.</summary>
public sealed record FlowUnit(string Entity, string Body, IReadOnlyList<FlowItem> Items);

/// <summary>A concurrent item of a unit.</summary>
public abstract record FlowItem;

/// <summary>A concurrent statement (assignment, assertion, procedure call), drawn as one step.</summary>
public sealed record FlowConcurrent(string Text) : FlowItem;

/// <summary>A process: its position among the unit's items (1-based), its sensitivity and its body.</summary>
public sealed record FlowProcess(int Index, IReadOnlyList<string> Sensitivity, IReadOnlyList<FlowNode> Body) : FlowItem;

/// <summary>One sequential element of a process body.</summary>
public abstract record FlowNode;

/// <summary>A statement drawn as one step (its text as written).</summary>
public sealed record FlowStep(string Text) : FlowNode;

/// <summary>One branch of a decision: its condition (null for <c>else</c>) and body.</summary>
public sealed record FlowBranch(string? Condition, IReadOnlyList<FlowNode> Body);

/// <summary><c>if … elsif … else</c>.</summary>
public sealed record FlowDecision(IReadOnlyList<FlowBranch> Branches) : FlowNode;

/// <summary>One alternative of a switch: its choices as written (<c>others</c>) and body.</summary>
public sealed record FlowCase(string Label, bool IsOthers, IReadOnlyList<FlowNode> Body);

/// <summary><c>case</c>: its selector as written and alternatives.</summary>
public sealed record FlowSwitch(string Selector, IReadOnlyList<FlowCase> Cases) : FlowNode;

/// <summary>The kind of a loop.</summary>
public enum FlowLoopKind
{
    /// <summary><c>for</c>.</summary>
    For,
    /// <summary><c>while</c>.</summary>
    While,
    /// <summary><c>loop … end loop</c>.</summary>
    Plain,
}

/// <summary>A loop and its body.</summary>
public sealed record FlowLoop(FlowLoopKind Kind, string Text, IReadOnlyList<FlowNode> Body) : FlowNode;
