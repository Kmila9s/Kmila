using System.Globalization;
using System.Text;
using Kmila.Frontend;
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
        var ports = spec.Ports.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var sb = new StringBuilder();
        sb.AppendLine("library ieee;");
        sb.AppendLine("use ieee.std_logic_1164.all;");
        if (spec.Ports.Any(p => MarkOf(p) is "signed" or "unsigned")) sb.AppendLine("use ieee.numeric_std.all;");
        sb.AppendLine($"entity {TopName} is");
        sb.AppendLine($"end entity {TopName};");
        sb.AppendLine($"architecture generated of {TopName} is");
        foreach (var p in spec.Ports)
        {
            string init = spec.Initials.TryGetValue(p.Name, out var v) ? $" := {Literal(p, v)}" : "";
            sb.AppendLine($"  signal {p.Name} : {Type(p)}{init};");
        }
        sb.AppendLine("begin");
        sb.AppendLine($"  dut: entity work.{spec.Top} port map (");
        sb.AppendLine(string.Join(",\n", spec.Ports.Select(p => $"    {p.Name} => {p.Name}")));
        sb.AppendLine("  );");
        foreach (var c in spec.Clocks)
        {
            sb.AppendLine("  process");
            sb.AppendLine("  begin");
            sb.AppendLine($"    {c.Port} <= '{(c.InitialHigh ? '1' : '0')}';");
            sb.AppendLine("    loop");
            sb.AppendLine($"      wait for {Time(c.HalfPeriodFs)};");
            sb.AppendLine($"      {c.Port} <= not {c.Port};");
            sb.AppendLine("    end loop;");
            sb.AppendLine("  end process;");
        }
        sb.AppendLine("  process");
        sb.AppendLine("  begin");
        ulong now = 0;
        foreach (var group in spec.Events.GroupBy(e => e.TimeFs).OrderBy(g => g.Key))
        {
            if (group.Key > now) sb.AppendLine($"    wait for {Time(group.Key - now)};");
            now = group.Key;
            foreach (var e in group)
                sb.AppendLine($"    {e.Port} <= {Literal(ports[e.Port], e.Value)};");
        }
        sb.AppendLine("    wait;");
        sb.AppendLine("  end process;");
        sb.AppendLine("end architecture generated;");
        return sb.ToString();
    }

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
        throw new NotSupportedException(
            $"harness: port {p.Name} is declared as \"{p.Mark}\" ({(p.IsVector ? $"{p.Width} bits" : "scalar")}); the VHDL harness " +
            "declares std_logic/std_ulogic/bit (and their vectors), signed, unsigned, integer, natural, positive and boolean ports only");
    }

    /// <summary>A time literal: in ns when <paramref name="fs"/> is a whole number of them, else in fs.</summary>
    private static string Time(ulong fs) => fs % (ulong)Interpreter.Vhdl.Models.PhysicalTime.FsPerNs == 0
        ? (fs / (ulong)Interpreter.Vhdl.Models.PhysicalTime.FsPerNs).ToString(CultureInfo.InvariantCulture) + " ns"
        : fs.ToString(CultureInfo.InvariantCulture) + " fs";

    /// <summary>A stimulus value as a VHDL literal of the port's type (bits only: the harness never reinterprets a value).</summary>
    private static string Literal(HarnessPort p, string value)
    {
        string mark = MarkOf(p);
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
}
