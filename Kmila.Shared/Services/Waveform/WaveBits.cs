using Kmila.Shared.Models;

namespace Kmila.Shared.Services.Waveform;

/// <summary>
/// The bits a waveform transition holds, as the viewer shows them and the VCD writes them: one
/// level of a single bit (with its metavalue) and the MSB-first bit string of a bus or an integer.
/// </summary>
public static class WaveBits
{
    /// <summary>A std_logic transition as one character: 1/0, or the metavalue it holds.</summary>
    public static string Level(WaveformTransition t) =>
        t.Value.HasValue ? (t.Value.Value >= 0.5 ? "1" : "0") : MetaLevel(t);

    /// <summary>The metavalue a std_logic transition holds (U, X, Z, W, L, H, -), or X.</summary>
    public static string MetaLevel(WaveformTransition t)
    {
        string raw = t.Bits ?? t.Label ?? "";
        return raw.Length == 1 && Interpreter.Models.StdLogic.IsValue(raw[0])
            ? Interpreter.Models.StdLogic.Norm(raw[0]).ToString() : "X";
    }

    /// <summary>
    /// Resolves the MSB-first bit string for a transition. Vectors use the raw
    /// <see cref="WaveformTransition.Bits"/> (preserving X/U/Z), falling back to
    /// the numeric value at the signal's width. Integers are treated as 32-bit
    /// two's-complement so every base is well-defined.
    /// </summary>
    public static string? ResolveBits(WaveformTransition t, WaveformSignal s)
    {
        if (s.DataType == "std_logic_vector")
        {
            if (!string.IsNullOrEmpty(t.Bits)) return t.Bits;
            if (t.Value.HasValue && t.Value.Value >= 0)
            {
                long lv = (long)t.Value.Value;
                int w = Math.Max(1, s.BitWidth);
                var bld = new System.Text.StringBuilder(w);
                for (int i = w - 1; i >= 0; i--) bld.Append(((lv >> i) & 1) == 1 ? '1' : '0');
                return bld.ToString();
            }
            return null;
        }
        if (s.DataType == "integer")
        {
            if (!t.Value.HasValue) return null;
            uint uv = unchecked((uint)(int)t.Value.Value);
            return Convert.ToString(uv, 2).PadLeft(32, '0');
        }
        return null;
    }
}
