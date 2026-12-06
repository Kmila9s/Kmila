using Interpreter.Ir;

namespace Kmila.Shared.Services.Flow;

/// <summary>
/// Builds the <see cref="FlowDiagram"/> of described designs from the IR (v3.2.4 F): written
/// processes with their bodies, everything else (concurrent assignments, assertions and calls,
/// generates already unrolled) as concurrent steps. Reads only the public IR.
/// </summary>
public static class FlowModelBuilder
{
    /// <summary>The flow of <paramref name="designs"/>, in order.</summary>
    public static FlowDiagram Build(IEnumerable<IrDesign> designs) => new([.. designs.Select(Unit)]);

    /// <summary>The flow of one design unit.</summary>
    public static FlowUnit Unit(IrDesign design)
    {
        using var load = design.Context.Enter(); // descriptions compile in the design's load (v3.2.7 C1)
        var items = new List<FlowItem>(design.Processes.Count);
        foreach (var process in design.Processes)
        {
            int index = items.Count + 1;
            items.Add(process.Origin == IrProcessOrigin.Written
                ? new FlowProcess(index, [.. process.Sensitivity.Select(s => s.Name)], Nodes(process.Body))
                : new FlowConcurrent(ConcurrentText(process)));
        }
        return new FlowUnit(design.Name, design.BodyName ?? "(arch)", items);
    }

    /// <summary>
    /// The text of an equivalent process: its first statement that is not the wait the front-end
    /// added (a concurrent call of a procedure that waits, G120, ends with one).
    /// </summary>
    private static string ConcurrentText(IrProcess process) =>
        process.Body.FirstOrDefault(s => s is not IrWait) is { } statement ? Text(statement) : string.Empty;

    private static IReadOnlyList<FlowNode> Nodes(IReadOnlyList<IrStatement> body) => [.. body.Select(s => s.Accept(NodeOf.Instance))];

    /// <summary>A statement's text as diagrams show it: a selected assignment summarised with its alternatives' count (F1).</summary>
    private static string Text(IrStatement statement) =>
        statement is IrAssign { Kind: IrAssignKind.Selected } selected
            ? $"with {selected.SelectorText} select {selected.TargetText} {(selected.IsVariable ? ":=" : "<=")} … ({selected.Alternatives.Count} branches)"
            : statement.Text;

    private sealed class NodeOf : IIrStatementVisitor<FlowNode>
    {
        public static readonly NodeOf Instance = new();

        public FlowNode Visit(IrIf statement) =>
            new FlowDecision([.. statement.Branches.Select(b => new FlowBranch(b.IsElse ? null : b.Condition?.Text, Nodes(b.Body)))]);

        public FlowNode Visit(IrCase statement) =>
            new FlowSwitch(statement.SelectorText, [.. statement.Alternatives.Select(a => new FlowCase(a.Text, a.IsOthers, Nodes(a.Body)))]);

        public FlowNode Visit(IrLoop statement) => new FlowLoop(statement.Kind switch
        {
            IrLoopKind.For => FlowLoopKind.For,
            IrLoopKind.While => FlowLoopKind.While,
            _ => FlowLoopKind.Plain,
        }, statement.Text, Nodes(statement.Body));

        public FlowNode Visit(IrAssign statement) => new FlowStep(Text(statement));
        public FlowNode Visit(IrLoopControl statement) => new FlowStep(statement.Text);
        public FlowNode Visit(IrWait statement) => new FlowStep(statement.Text);
        public FlowNode Visit(IrCall statement) => new FlowStep(statement.Text);
        public FlowNode Visit(IrAction statement) => new FlowStep(statement.Text);
        public FlowNode Visit(IrReturn statement) => new FlowStep(statement.Text);
    }
}
