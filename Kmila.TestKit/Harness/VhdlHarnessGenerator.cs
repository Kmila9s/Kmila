using System.Globalization;
using System.Text;
using Kmila.Frontend;
using Interpreter.Ir;
using Interpreter.Vhdl.Models;

namespace Kmila.TestKit.Harness;

/// <summary>
/// VHDL testbench for a <see cref="HarnessSpec"/>: one signal per DUT port
/// (<c>std_logic</c> or <c>std_logic_vector(w-1 downto 0)</c>, with any initial
/// value), the DUT by direct entity instantiation, a process per clock and one
/// process that applies the timed inputs and then waits forever.
/// </summary>
public sealed class VhdlHarnessGenerator : IHarnessGenerator
{
    /// <inheritdoc />
    public HdlLanguage Language => HdlLanguages.Vhdl;

    /// <inheritdoc />
    public string TopName => "kmila_harness";

    /// <inheritdoc />
    public string Generate(HarnessSpec spec)
    {
        var ports = spec.Ports.ToDictionary(p => p.Name, Names.Comparer);
        var observers = spec.Ports.Where(p => p.IsOutput).SelectMany(Observers).ToList();
        var sb = new StringBuilder();
        void Line(FormattableString text) => sb.AppendLine(FormattableString.Invariant(text));
        sb.AppendLine("library ieee;");
        sb.AppendLine("use ieee.std_logic_1164.all;");
        // numeric_std for a signed/unsigned port, or for the observer of such a record field.
        if (spec.Ports.Any(p => MarkOf(p) is "signed" or "unsigned"
                || (p.IsOutput && p.Leaves?.Any(l => Names.Same(l.Type.Name, "signed") || Names.Same(l.Type.Name, "unsigned")) == true)))
            sb.AppendLine("use ieee.numeric_std.all;");
        // The package of each port type the DUT takes from one (an enumeration, a record, an array type, v3.3.2 F).
        foreach (var origin in spec.Ports.Select(p => p.Origin).OfType<string>().Distinct(Names.Comparer))
            Line($"use work.{origin}.all;");
        Line($"entity {TopName} is");
        Line($"end entity {TopName};");
        Line($"architecture generated of {TopName} is");
        foreach (var p in spec.Ports)
        {
            string init = spec.Initials.TryGetValue(p.Name, out var v) ? $" := {Literal(p, v)}" : "";
            Line($"  signal {p.Name} : {Type(p)}{init};");
        }
        foreach (var o in observers) Line($"  signal {o.Name} : {o.Type};");
        sb.AppendLine("begin");
        Line($"  dut: entity work.{spec.Top} port map (");
        sb.AppendLine(string.Join(",\n", spec.Ports.Select(p => $"    {p.Name} => {p.Name}")));
        sb.AppendLine("  );");
        // What the reference simulator does not dump (an enumeration, a record, an array of vectors), as signals it does.
        foreach (var o in observers) Line($"  {o.Name} <= {o.Expression};");
        foreach (var c in spec.Clocks)
        {
            sb.AppendLine("  process");
            sb.AppendLine("  begin");
            Line($"    {c.Port} <= '{(c.InitialHigh ? '1' : '0')}';");
            sb.AppendLine("    loop");
            Line($"      wait for {Time(c.HalfPeriodFs)};");
            Line($"      {c.Port} <= not {c.Port};");
            sb.AppendLine("    end loop;");
            sb.AppendLine("  end process;");
        }
        sb.AppendLine("  process");
        sb.AppendLine("  begin");
        ulong now = 0;
        foreach (var group in spec.Events.GroupBy(e => e.TimeFs).OrderBy(g => g.Key))
        {
            if (group.Key > now) Line($"    wait for {Time(group.Key - now)};");
            now = group.Key;
            foreach (var e in group)
                Line($"    {e.Port} <= {Literal(ports[e.Port], e.Value)};");
        }
        sb.AppendLine("    wait;");
        sb.AppendLine("  end process;");
        sb.AppendLine("end architecture generated;");
        return sb.ToString();
    }

    // Names as VHDL compares them (identifiers ignore case; a character literal is exact).
    private static IrNames Names => HdlLanguages.Vhdl.Names;

    /// <summary>The prefix of the harness's observer signals (<see cref="Observers"/>).</summary>
    public const string ObserverPrefix = "kmila_obs_";

    /// <summary>A signal the harness adds to observe part of an output port: its name, type and the expression that drives it.</summary>
    private sealed record Observer(string Name, string Type, string Expression);

    /// <summary>
    /// The observers of output port <paramref name="p"/> whose type the reference simulator does not dump (v3.3.2 F): an
    /// enumeration by its position (<c>T'pos</c>), a record by one signal per scalar leaf and an array of vectors by one
    /// signal per element. Kmila runs the same harness, so the two sides compare these signals; none for any other port.
    /// </summary>
    private static IEnumerable<Observer> Observers(HarnessPort p)
    {
        string root = ObserverPrefix + p.Name;
        switch (p.Kind)
        {
            case IrTypeKind.Enum when p.Mark is { } mark:
                yield return new Observer(root, "integer", $"{mark}'pos({p.Name})");
                break;
            case IrTypeKind.Record when p.Leaves is { } leaves:
                foreach (var leaf in leaves)
                {
                    string name = $"{root}_{leaf.Path.Replace('.', '_')}", field = $"{p.Name}.{leaf.Path}";
                    yield return leaf.Kind switch
                    {
                        IrTypeKind.Enum when leaf.Type.Name is { } t => new Observer(name, "integer", $"{t}'pos({field})"),
                        IrTypeKind.Integer => new Observer(name, "integer", field),
                        IrTypeKind.Boolean => new Observer(name, "boolean", field),
                        IrTypeKind.Real => new Observer(name, "real", field),
                        IrTypeKind.Logic or IrTypeKind.Bit => new Observer(name, leaf.Type.Name ?? "std_logic", field),
                        IrTypeKind.LogicVector => new Observer(name, VectorType(leaf.Type.Name, leaf.Width), field),
                        _ => throw new NotSupportedException(
                            $"harness: field {field} of output port {p.Name} ({p.Mark}) is a {leaf.Kind} ({leaf.Type.Name}); the VHDL harness observes " +
                            "logic, vector, integer, boolean, real and enumerated fields only"),
                    };
                }
                break;
            case IrTypeKind.Array when p.ElementWidth > 0 && p.Range is { } range:
                foreach (int i in Indices(range))
                    yield return new Observer($"{root}_{(i < 0 ? "m" : "")}{Math.Abs(i).ToString(CultureInfo.InvariantCulture)}",
                        VectorType("std_logic_vector", p.ElementWidth), FormattableString.Invariant($"std_logic_vector({p.Name}({i}))"));
                break;
        }
    }

    /// <summary>The indices of <paramref name="range"/>, in its order.</summary>
    private static IEnumerable<int> Indices(IrRange range)
    {
        int step = range.Left <= range.Right ? 1 : -1;
        for (int i = range.Left; i != range.Right + step; i += step) yield return i;
    }

    /// <summary>A vector type of <paramref name="width"/> elements: a standard mark constrained, any other (a constrained subtype) as it is.</summary>
    private static string VectorType(string? mark, int width) =>
        mark is null || Vectors.Contains(mark, Names.Comparer)
            ? FormattableString.Invariant($"{mark ?? "std_logic_vector"}({width - 1} downto 0)")
            : mark;

    private static readonly HashSet<string> Scalars = ["std_logic", "std_ulogic", "bit"];
    private static readonly HashSet<string> Vectors = ["std_logic_vector", "std_ulogic_vector", "bit_vector", "signed", "unsigned"];
    private static readonly HashSet<string> Integers = ["integer", "natural", "positive"];

    /// <summary>The port's declared mark in lower case; std_logic(_vector) by its width when the DUT's is unknown.</summary>
    private static string MarkOf(HarnessPort p) =>
        p.Mark?.ToLowerInvariant() ?? (p.IsVector ? "std_logic_vector" : "std_logic");

    /// <summary>
    /// The harness signal's type: the DUT port's declared mark (v3.3.1 B), a vector constrained to its width. A mark the
    /// harness cannot spell (an enumeration, a record, an array of the design's own type) is an error naming the port.
    /// </summary>
    private static string Type(HarnessPort p)
    {
        string mark = MarkOf(p);
        if (Vectors.Contains(mark) && p.IsVector) return $"{mark}({p.Width - 1} downto 0)";
        if ((Scalars.Contains(mark) && !p.IsVector) || Integers.Contains(mark) || mark == "boolean") return mark;
        // A type of the design's own packages (v3.3.2 F): made visible by its package's use clause, declared as the DUT does.
        if (p.Kind is IrTypeKind.Enum or IrTypeKind.Record or IrTypeKind.Array && p.Origin is not null && p.Mark is { } own) return own;
        throw new NotSupportedException(
            $"harness: port {p.Name} is declared as \"{p.Mark}\" ({(p.IsVector ? $"{p.Width} bits" : "scalar")}); the VHDL harness " +
            "declares std_logic/std_ulogic/bit (and their vectors), signed, unsigned, integer, natural, positive and boolean ports, " +
            "and enumerations, records and arrays of a package of the design");
    }

    /// <summary>A time literal: in ns when <paramref name="fs"/> is a whole number of them, else in fs.</summary>
    private static string Time(ulong fs) => fs % (ulong)Interpreter.Vhdl.Models.PhysicalTime.FsPerNs == 0
        ? (fs / (ulong)Interpreter.Vhdl.Models.PhysicalTime.FsPerNs).ToString(CultureInfo.InvariantCulture) + " ns"
        : fs.ToString(CultureInfo.InvariantCulture) + " fs";

    /// <summary>A stimulus value as a VHDL literal of the port's type (bits only: the harness never reinterprets a value).</summary>
    private static string Literal(HarnessPort p, string value)
    {
        string mark = MarkOf(p);
        switch (p.Kind)
        {
            case IrTypeKind.Enum: return EnumLiteral(p.Name, p.EnumLiterals, value.Trim());
            case IrTypeKind.Record when p.Leaves is { } leaves: return Aggregate(p, leaves, Bits(p, value));
            case IrTypeKind.Array when p.ElementWidth > 0:
                string all = Bits(p, value);
                return "(" + string.Join(", ", Enumerable.Range(0, all.Length / p.ElementWidth)
                    .Select(i => $"\"{all.Substring(i * p.ElementWidth, p.ElementWidth)}\"")) + ")";
        }
        if (Integers.Contains(mark))
            return long.TryParse(value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long n)
                ? n.ToString(CultureInfo.InvariantCulture)
                : throw new NotSupportedException($"harness: value '{value}' for {p.Name} is not an integer literal ({mark})");
        if (mark == "boolean")
            return bool.TryParse(value.Trim(), out bool b) ? (b ? "true" : "false")
                : throw new NotSupportedException($"harness: value '{value}' for {p.Name} is not a boolean literal");
        string bits = value.Trim().Trim('"', '\'');
        if (bits.Length == 0 || !StdLogic.IsVector(bits))
            throw new NotSupportedException($"harness: value '{value}' for {p.Name} is not a std_logic literal");
        if (!p.IsVector)
        {
            if (bits.Length != 1) throw new NotSupportedException($"harness: value '{value}' does not fit scalar {p.Name}");
            return $"'{bits.ToUpperInvariant()}'";
        }
        if (bits.Length != p.Width) throw new NotSupportedException($"harness: value '{value}' has {bits.Length} bits, {p.Name} has {p.Width}");
        return $"\"{bits.ToUpperInvariant()}\"";
    }

    /// <summary>The characters of a record or array value: exactly the port's width, every one a logic value.</summary>
    private static string Bits(HarnessPort p, string value)
    {
        string bits = value.Trim().Trim('"', '\'').ToUpperInvariant();
        if (bits.Length != p.Width || !StdLogic.IsVector(bits))
            throw new NotSupportedException($"harness: value '{value}' for {p.Name} ({p.Mark}) is not {p.Width} logic characters (the record or array as stored)");
        return bits;
    }

    /// <summary>An enumeration literal as declared: <paramref name="value"/> is the literal (or its position).</summary>
    private static string EnumLiteral(string where, IReadOnlyList<string>? literals, string value)
    {
        if (literals is not null)
        {
            // A character literal ('a') is exact; an identifier matches by the language's rule (IrNames.SameLiteral).
            var found = literals.FirstOrDefault(l => Names.SameLiteral(l, value));
            if (found is not null) return found;
            if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) && index < literals.Count) return literals[index];
        }
        throw new NotSupportedException($"harness: value '{value}' for {where} is not one of its literals ({string.Join(", ", literals ?? [])})");
    }

    /// <summary>
    /// A record value as a named aggregate (<c>(st => run, hdr => (len => 3))</c>): each leaf's characters of
    /// <paramref name="bits"/> as a literal of its class; nested records by the leaves' paths.
    /// </summary>
    private static string Aggregate(HarnessPort p, IReadOnlyList<IrRecordLeaf> leaves, string bits)
    {
        string Level(IEnumerable<(string[] Path, IrRecordLeaf Leaf)> items, int depth) =>
            "(" + string.Join(", ", items.GroupBy(x => x.Path[depth], Names.Comparer).Select(g =>
                g.First().Path.Length == depth + 1 ? $"{g.Key} => {LeafLiteral(p, g.First().Leaf, bits.Substring(g.First().Leaf.Offset, g.First().Leaf.Width))}"
                                                   : $"{g.Key} => {Level(g, depth + 1)}")) + ")";
        return Level(leaves.Select(l => (l.Path.Split('.'), l)), 0);
    }

    /// <summary>The literal of one record leaf for its <paramref name="bits"/>.</summary>
    private static string LeafLiteral(HarnessPort p, IrRecordLeaf leaf, string bits) => leaf.Kind switch
    {
        IrTypeKind.Logic or IrTypeKind.Bit => $"'{bits}'",
        IrTypeKind.LogicVector => $"\"{bits}\"",
        IrTypeKind.Integer => ((long)leaf.Decode(bits)).ToString(CultureInfo.InvariantCulture),
        IrTypeKind.Boolean => (bool)leaf.Decode(bits) ? "true" : "false",
        IrTypeKind.Enum => EnumLiteral($"{p.Name}.{leaf.Path}", leaf.EnumLiterals, leaf.Decode(bits).ToString() ?? ""),
        IrTypeKind.Real => RealLiteral((double)leaf.Decode(bits)),
        _ => throw new NotSupportedException($"harness: field {p.Name}.{leaf.Path} ({leaf.Type.Name}) is a {leaf.Kind}; the VHDL harness writes logic, vector, integer, boolean, real and enumerated fields only"),
    };

    /// <summary>A real literal: always with a decimal point (<c>1.0E20</c>), as VHDL requires.</summary>
    private static string RealLiteral(double d)
    {
        string r = d.ToString("R", CultureInfo.InvariantCulture);
        if (r.Contains('.', StringComparison.Ordinal)) return r;
        int e = r.IndexOfAny(['E', 'e']);
        return e < 0 ? r + ".0" : r[..e] + ".0" + r[e..];
    }
}
