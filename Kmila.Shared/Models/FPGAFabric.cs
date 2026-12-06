using System.Text.Json.Serialization;
using Interpreter.Synthesis;

namespace Kmila.Shared.Models;

/// <summary>
/// The <c>fabric</c> block of a device JSON (v3.2.6 L1): what the family's fabric offers the
/// technology mapping, taken from its data sheet. The resource estimate reads it as a
/// <see cref="FabricProfile"/> and never asks which family it is: a new family is a new block
/// in the catalog, not a branch in the mapper.
/// </summary>
public class FPGAFabric
{
    /// <summary>Inputs of one LUT (4: iCE40, Cyclone IV, ECP5; 6: Spartan-6, Artix-7).</summary>
    [JsonPropertyName("lut_inputs")]
    public int LutInputs { get; set; }

    /// <summary>Adders and subtractors use a dedicated carry chain (one LUT per bit).</summary>
    [JsonPropertyName("carry_chain")]
    public bool CarryChain { get; set; }

    /// <summary>The flip-flops have a clock-enable input.</summary>
    [JsonPropertyName("ff_clock_enable")]
    public bool FfClockEnable { get; set; }

    /// <summary>The flip-flops have a synchronous and an asynchronous reset/set input.</summary>
    [JsonPropertyName("ff_reset")]
    public bool FfReset { get; set; }

    /// <summary>Bits of one block RAM (0: none).</summary>
    [JsonPropertyName("bram_bits")]
    public int BramBits { get; set; }

    /// <summary>The smallest memory placed in block RAM (smaller ones are logic).</summary>
    [JsonPropertyName("min_bram_bits")]
    public int MinBramBits { get; set; }

    /// <summary>Block RAM reads are registered: a memory read without a register stays in logic.</summary>
    [JsonPropertyName("bram_sync_read_only")]
    public bool BramSyncReadOnly { get; set; }

    /// <summary>Operand width of one hard multiplier (0: none, multipliers become LUTs).</summary>
    [JsonPropertyName("dsp_width")]
    public int DspWidth { get; set; }

    /// <summary>The block as the profile the estimate reads.</summary>
    /// <param name="family">The family the block describes (the device's <c>family</c>).</param>
    /// <returns>The fabric profile of the family.</returns>
    /// <exception cref="InvalidOperationException">The block declares fewer than 2 LUT inputs: the device JSON is incomplete.</exception>
    public FabricProfile ToProfile(string family) => LutInputs >= 2
        ? new FabricProfile(family, LutInputs, CarryChain, FfClockEnable, FfReset, BramBits, MinBramBits, BramSyncReadOnly, DspWidth)
        : throw new InvalidOperationException(
            $"The 'fabric' block of the '{family}' device declares lut_inputs = {LutInputs}; a LUT has at least 2 inputs. " +
            "Set lut_inputs from the family's data sheet (4 or 6), or remove the block to use the generic profile.");
}
