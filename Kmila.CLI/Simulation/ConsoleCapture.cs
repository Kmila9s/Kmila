using System.Text;

namespace Kmila.CLI.Simulation;

/// <summary>
/// Takes what the process writes to <see cref="Console.Out"/> from <see cref="Start"/> to <see cref="Dispose"/>, so the
/// engine's chatter stays out of a command's stdout. The console belongs to the whole process, so any thread may write
/// while <see cref="Text"/> is read: both hold the same lock (a <see cref="StringWriter"/> read then throws
/// «chunkLength was out of range», or loses text).
/// </summary>
public sealed class ConsoleCapture : TextWriter
{
    private readonly StringBuilder _text = new();
    private readonly TextWriter _original;

    private ConsoleCapture(TextWriter original) => _original = original;

    /// <summary>Starts capturing; disposing the result gives the console back.</summary>
    public static ConsoleCapture Start()
    {
        var capture = new ConsoleCapture(Console.Out);
        Console.SetOut(capture);
        return capture;
    }

    /// <summary>What was written so far.</summary>
    public string Text
    {
        get { lock (_text) return _text.ToString(); }
    }

    /// <inheritdoc/>
    public override Encoding Encoding => Encoding.Unicode;

    // TextWriter sends every other Write and WriteLine through these three.
    /// <inheritdoc/>
    public override void Write(char value) { lock (_text) _text.Append(value); }

    /// <inheritdoc/>
    public override void Write(char[] buffer, int index, int count) { lock (_text) _text.Append(buffer, index, count); }

    /// <inheritdoc/>
    public override void Write(string? value) { lock (_text) _text.Append(value); }

    // A line and its end go in together, so lines of two threads do not mix.
    /// <inheritdoc/>
    public override void WriteLine(string? value) { lock (_text) _text.Append(value).Append(CoreNewLine); }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing) Console.SetOut(_original);
        base.Dispose(disposing);
    }
}
