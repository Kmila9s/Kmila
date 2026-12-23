using Kmila.Shared.Services.Vcd;

namespace Kmila.Shared.Services.Agents;

/// <summary>
/// A signal of a run as an agent names it (UI2-G1, v3.3.2): since v3.3.2 a run lists each signal by its path below the
/// design and its declared range (<c>u_mid.cnt[7:0]</c>); an agent may give that, the path (<c>u_mid.cnt</c>) or the leaf
/// (<c>cnt</c>; the shallowest declaration wins, as <see cref="VcdDocument.ByName"/> says). Names compare by the design's
/// language (<see cref="VcdDocument.Names"/>). Shared by <c>/mcp</c> and <c>kmila-mcp</c>.
/// </summary>
public static class SignalLookup
{
    /// <summary>The signal <paramref name="name"/> refers to in <paramref name="vcd"/>, or null when none.</summary>
    public static VcdSignal? Find(VcdDocument vcd, string name)
    {
        var given = name.Trim();
        // The declared range a run lists after the name (`cnt[7:0]`) is not part of its path.
        var path = given.EndsWith(']') && given.LastIndexOf('[') is > 0 and var open ? given[..open] : given;
        return vcd.ByPath.GetValueOrDefault(path) ?? vcd.ByName.GetValueOrDefault(path);
    }
}
