namespace Kmila.Shared.Services.Ui;

/// <summary>What the user selected in the editor: a signal, a problem or a Visual widget.</summary>
public abstract record SelectionItem;

/// <summary>A signal or port, by its name in the design.</summary>
public sealed record SignalSelection(string Name) : SelectionItem;

/// <summary>A problem of the last build.</summary>
public sealed record ProblemSelection(Problem Problem) : SelectionItem;

/// <summary>A widget of the Visual editor, by its id (UI1-E).</summary>
public sealed record WidgetSelection(string Id) : SelectionItem;

/// <summary>
/// The editor's one selection (UI1; the plan calls it Selection, a name BlazorMonaco already
/// uses in every page): the inspector, the signal card, the design tree and the
/// waveform read it. It extends <see cref="SignalCursorBus"/>: a selected signal is published as
/// the bus's selected net, so the waveform row and the schematic wire light up with it, and a
/// net picked on the schematic becomes the selection here.
/// </summary>
public sealed class EditorSelection : IDisposable
{
    private readonly SignalCursorBus _cursor;

    public EditorSelection(SignalCursorBus cursor)
    {
        _cursor = cursor;
        _cursor.OnChange += OnCursorChanged;
    }

    /// <summary>The selected item, or null when nothing is selected.</summary>
    public SelectionItem? Current { get; private set; }

    /// <summary>The selected signal's name, when the selection is a signal.</summary>
    public string? SignalName => (Current as SignalSelection)?.Name;

    /// <summary>The selected problem, when the selection is a problem.</summary>
    public Problem? Problem => (Current as ProblemSelection)?.Problem;

    /// <summary>Raised after <see cref="Current"/> changed.</summary>
    public event Action? Changed;

    /// <summary>Selects the signal or port <paramref name="name"/>.</summary>
    public void SelectSignal(string name)
    {
        if (string.Equals(SignalName, name, StringComparison.Ordinal)) return;
        Current = new SignalSelection(name);
        _cursor.SetSelectedNet(name);
        Changed?.Invoke();
    }

    /// <summary>Selects a problem of the last build.</summary>
    public void SelectProblem(Problem problem)
    {
        Current = new ProblemSelection(problem);
        _cursor.SetSelectedNet(null);
        Changed?.Invoke();
    }

    /// <summary>Selects a Visual widget (UI1-E).</summary>
    public void SelectWidget(string id)
    {
        Current = new WidgetSelection(id);
        _cursor.SetSelectedNet(null);
        Changed?.Invoke();
    }

    /// <summary>Clears the selection.</summary>
    public void Clear()
    {
        if (Current is null) return;
        Current = null;
        _cursor.SetSelectedNet(null);
        Changed?.Invoke();
    }

    // A net picked elsewhere (the schematic) becomes the selection; a cleared net clears a selected signal.
    private void OnCursorChanged()
    {
        var net = _cursor.SelectedNet;
        if (string.Equals(net, SignalName, StringComparison.Ordinal)) return;
        if (net is not null) Current = new SignalSelection(net);
        else if (Current is SignalSelection) Current = null;
        else return;
        Changed?.Invoke();
    }

    public void Dispose() => _cursor.OnChange -= OnCursorChanged;
}
