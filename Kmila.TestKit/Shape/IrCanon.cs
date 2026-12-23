using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using Interpreter.Ir;
using Interpreter.Ir.Statements;

namespace Kmila.TestKit.Shape;

/// <summary>
/// The public IR of a design as canonical text (v3.3.1 0, <c>SimulatorBench irdump</c>): its objects, processes with
/// their sensitivity and statements, expression trees, instances, the scope tree and the subprograms they call. Every public property
/// is written by name, sorted, so a refactor of the IR that keeps what it describes gives the same text; a property
/// that fails is written as its error, with the statement's line, instead of stopping the dump.
/// </summary>
public static class IrCanon
{
    /// <summary>The text of <paramref name="design"/>.</summary>
    public static string Of(IrDesign design)
    {
        var w = new Writer();
        var sb = w.Out;
        sb.Append(CultureInfo.InvariantCulture, $"design {design.Name} language={design.Language} body={design.BodyName ?? "∅"} hasBody={design.HasBody}\n");
        foreach (var (label, list) in new[] { ("port", design.Ports), ("generic", design.Generics), ("signal", design.Signals) })
            foreach (var s in list) { sb.Append(label).Append(' '); w.Value(s, 1, define: true); sb.Append('\n'); }
        foreach (var i in design.Instances) { sb.Append("instance "); w.Value(i, 1); sb.Append('\n'); }
        // The scope tree (v3.3.2 B): only when the design has scopes below its top, so a flat design's text stays as it was.
        if (design.ScopeTree.Children.Count > 0) { sb.Append("scopes "); w.Value(design.ScopeTree, 1); sb.Append('\n'); }
        int n = 0;
        foreach (var p in design.Processes)
        {
            sb.Append(CultureInfo.InvariantCulture, $"process #{n++} ");
            w.Value(p, 1);
            sb.Append('\n');
        }
        w.WriteSubprograms();
        return sb.ToString();
    }

    private sealed class Writer
    {
        private const int MaxDepth = 200;
        public readonly StringBuilder Out = new();
        private readonly Dictionary<IrSubprogram, int> _subprograms = new(ReferenceEqualityComparer.Instance);
        private readonly List<IrSubprogram> _pending = [];

        public void WriteSubprograms()
        {
            // A subprogram's body names the subprograms it calls: written once each, in the order first met.
            for (int k = 0; k < _pending.Count; k++)
            {
                Out.Append(CultureInfo.InvariantCulture, $"subprogram #{k} ");
                Properties(_pending[k], _pending[k].GetType(), 1, skip: null);
                Out.Append('\n');
            }
        }

        public void Value(object? value, int depth, bool define = false)
        {
            if (depth > MaxDepth)
                throw new InvalidOperationException($"the IR nests deeper than {MaxDepth} levels at a {value?.GetType().Name}: a cycle the dump does not break");
            switch (value)
            {
                case null: Out.Append('∅'); return;
                case string s: Out.Append('"').Append(s.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal)).Append('"'); return;
                case char c: Out.Append('\'').Append(c).Append('\''); return;
                case bool b: Out.Append(b ? "true" : "false"); return;
                case Enum e: Out.Append(e.ToString()); return;
                case IFormattable f when value.GetType().IsPrimitive || value is decimal:
                    Out.Append(f.ToString(null, CultureInfo.InvariantCulture)); return;
                case IrValue v: Out.Append(v.Kind).Append(':').Append(v.ToString()); return;
                case IrSignal sig when !define:
                    Out.Append('@').Append(sig.Name); return;
                case IrSubprogram sub:
                    if (!_subprograms.TryGetValue(sub, out int id)) { id = _pending.Count; _subprograms[sub] = id; _pending.Add(sub); }
                    Out.Append(CultureInfo.InvariantCulture, $"sub#{id} {sub.Name}"); return;
                case IDictionary dict:
                    Out.Append('{');
                    foreach (var key in dict.Keys.Cast<object>().OrderBy(k => k.ToString(), StringComparer.Ordinal))
                    {
                        Value(key, depth + 1); Out.Append(": "); Value(dict[key], depth + 1); Out.Append(", ");
                    }
                    Out.Append('}'); return;
                case IEnumerable list:
                    Out.Append('[');
                    foreach (var item in list) { Newline(depth); Value(item, depth + 1); }
                    Out.Append(']'); return;
            }
            if (Described(value.GetType()) is { } type)
                Properties(value, type, depth, skip: value is IrSignal ? "Index" : null);
            else
                Out.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
        }

        // The public IR type a value is dumped as: its own, or the nearest public base in the IR (a front-end's subclass of
        // an IR type, such as the VHDL expression behind IrExpr, is dumped as the IR type: only the public IR is fixed).
        private static Type? Described(Type? type)
        {
            for (; type is not null; type = type.BaseType)
                if (type.IsPublic && type.Namespace is { } ns
                    && (ns.StartsWith("Interpreter.Ir", StringComparison.Ordinal) || ns.StartsWith("Parser.Models", StringComparison.Ordinal)))
                    return type;
            return null;
        }

        private void Properties(object value, Type type, int depth, string? skip)
        {
            Out.Append(type.Name).Append('(');
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                         .Where(p => p.GetIndexParameters().Length == 0 && p.Name != skip && p.Name != "EqualityContract"
                             // An expression node's Children repeat its named operands (Left, Right, Source…).
                             && !(value is Interpreter.Ir.Expressions.IrNode && p.Name == "Children"))
                         .OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                Newline(depth);
                Out.Append(p.Name).Append('=');
                object? v;
                try { v = p.GetValue(value); }
                catch (TargetInvocationException e) when (e.InnerException is not null)
                {
                    // A view that throws is part of what the IR describes: written as its error, the dump goes on.
                    Out.Append(CultureInfo.InvariantCulture, $"error: {e.InnerException.GetType().Name}: {e.InnerException.Message.Split('\n')[0].Trim()}");
                    continue;
                }
                Value(v, depth + 1);
            }
            Out.Append(')');
        }

        private void Newline(int depth) => Out.Append('\n').Append(' ', depth * 2);
    }
}
