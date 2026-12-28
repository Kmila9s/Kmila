using System.Diagnostics;
using System.Globalization;
using Kmila.Hardware.Boards;
using Kmila.Hardware.Discovery;
using Kmila.Hardware.Fpga;
using Kmila.Hardware.Protocol;
using Kmila.Hardware.Secrets;
using Kmila.Hardware.Transport;
using Kmila.Shared.Services;
using Kmila.Shared.Services.Board;

namespace Kmila.Board;

/// <summary>
/// <see cref="IBoardHost"/> over KmilaHardware (UI2-G2, P21): the same building blocks <c>kmila-board</c> uses, returning
/// data. One connection per host (a board takes one session at a time); every call on it is serialized. When the
/// hardware stream exposes a typed service of its own, this one moves there with the same contract (agreed 2026-12-22).
/// </summary>
public sealed class BoardService : IBoardHost, IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly string _boardsDir;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private BoardCatalog? _catalog;
    private ConnectedBoard? _board;

    /// <param name="boardsDir">The board catalog's folder; null: <c>boards/</c> next to this assembly.</param>
    public BoardService(string? boardsDir = null) =>
        _boardsDir = boardsDir ?? Path.Combine(AppContext.BaseDirectory, "boards");

    public BoardConnection? Connection { get; private set; }

    public event Action? Changed;

    private BoardCatalog Catalog
    {
        get
        {
            if (_catalog is not null) return _catalog;
            if (!Directory.Exists(_boardsDir))
                throw new BoardHostException($"The board catalog is missing: {_boardsDir} does not exist. Reinstall Kmila " +
                                             "(the catalog comes from KmilaHardware's boards/ folder).");
            try
            {
                return _catalog = BoardCatalog.Load(_boardsDir);
            }
            catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                throw new BoardHostException($"The board catalog in {_boardsDir} cannot be read: {e.Message}", e);
            }
        }
    }

    public IReadOnlyList<BoardInfo> Boards() =>
        [.. Catalog.All.OrderBy(b => b.Id, StringComparer.Ordinal).Select(Info)];

    private static BoardInfo Info(BoardModel b) => new(
        b.Id, b.Name, b.Mcu, b.Voltage, b.Verified,
        [.. b.Pins.Select(p => new BoardPinInfo(p.Name, p.Number, [.. p.Caps.Select(c => c.ToString())], p.Reserved, p.Note))]);

    public MapCheck CheckMap(string mapPath, BoardDesign design)
    {
        PinMap map;
        try
        {
            map = PinMap.Load(mapPath);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return new MapCheck(mapPath, null, [e.Message]);
        }
        BoardModel board;
        try
        {
            board = Catalog.Get(map.Board);
        }
        catch (KeyNotFoundException e)
        {
            return new MapCheck(mapPath, map.Board, [$"{mapPath}: {e.Message}"]);
        }
        var ports = design.Ports.Select(p => new DesignPort(p.Name, p.IsInput, p.IsOutput, p.Width, p.Low, p.High)).ToList();
        var blocks = design.Instances
            .Where(i => HardBlocks.Find(i.Unit) is not null)
            .Select(i => new DesignBlock(i.Label, i.Unit))
            .ToList();
        return new MapCheck(mapPath, map.Board, map.Validate(board, ports, blocks));
    }

    public async Task<IReadOnlyList<BoardAddressInfo>> FindAsync(CancellationToken ct = default)
    {
        var found = SerialLink.Ports().Select(p => new BoardAddressInfo(p, BoardAddressKind.Serial, null)).ToList();
        var net = await MdnsBrowser.BrowseAsync(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false);
        found.AddRange(net.Boards.Select(b => new BoardAddressInfo(
            b.BoardName, BoardAddressKind.Network,
            string.Join(" · ", new[] { b.Model, b.Firmware is null ? null : "firmware " + b.Firmware, b.Address.ToString(), b.Busy ? "busy" : null }
                .Where(s => s is not null)))));
        return found;
    }

    public Task<BoardConnection> ConnectAsync(string address, CancellationToken ct = default) => Locked(async () =>
    {
        await CloseAsync().ConfigureAwait(false);
        BoardAddress where;
        try
        {
            where = BoardAddress.Parse(address);
        }
        catch (FormatException e)
        {
            throw new BoardHostException($"'{address}' is not a board address: {e.Message}", e);
        }
        _board = await BoardConnector.ConnectAsync(where, new ConnectOptions { Timeout = Timeout, Secrets = SecretStores.ForThisSystem() }, ct)
            .ConfigureAwait(false);
        var hello = _board.Hello;
        Connection = new BoardConnection(_board.Link.Where, hello.BoardId, hello.Firmware.ToString(), hello.Variant.ToString(),
            hello.Firmware >= BoardSession.BlocksFirmware);
        return Connection;
    }, changes: true);

    public Task DisconnectAsync() => Locked(CloseAsync, changes: true);

    private async Task CloseAsync()
    {
        var board = _board;
        _board = null;
        Connection = null;
        if (board is not null) await board.DisposeAsync().ConfigureAwait(false);
    }

    public Task<BoardLoadResult> LoadAsync(byte[] kbit, string name, IProgress<int>? progress = null, CancellationToken ct = default) =>
        Locked(async () =>
        {
            string? warning;
            using (var fpga = Open(kbit, name))  // refused here, with the core's reason, before it travels
                warning = fpga.Pins.Count == 0 && !fpga.Blocks.SelectMany(b => b.Params).Any(p => p.Kind == FpgaParamKind.Pin)
                    ? $"{name} has no board pins: on the board the design runs without touching any pin (build it with a pin map)."
                    : null;
            var watch = Stopwatch.StartNew();
            await Session.FpgaLoadAsync(kbit, progress, Timeout, ct).ConfigureAwait(false);
            return new BoardLoadResult(kbit.Length, Crc32.Compute(kbit).ToString("x8", CultureInfo.InvariantCulture), watch.Elapsed, warning);
        }, changes: true);

    public Task RunAsync(BoardRunRequest run, CancellationToken ct = default) => Locked(async () =>
    {
        var settings = await SettingsAsync(run, ct).ConfigureAwait(false);
        await Session.FpgaRunAsync(settings, Timeout, ct).ConfigureAwait(false);
    }, changes: true);

    // FPGA_RUN's settings, with the clock port found in the .kbit the board keeps (as 'kmila-board fpga run --kbit').
    private async Task<FpgaRunSettings> SettingsAsync(BoardRunRequest run, CancellationToken ct)
    {
        if (run.Mode == BoardRunMode.Free)
        {
            if (run.Cycles != 0 || run.Clock is not null)
                throw new BoardHostException("A free run has no generated clock: it takes neither a clock port nor a number of cycles.");
            return new FpgaRunSettings(FpgaRunMode.Free, FpgaRunSettings.NoClock, 0, 0);
        }
        await RequireKeptAsync(run.Kbit, run.Name, ct).ConfigureAwait(false);
        byte port;
        using (var fpga = Open(run.Kbit, run.Name))
            port = (byte)fpga.IndexOf(ClockOf(fpga, run.Clock, run.Name));
        if (run.Mode == BoardRunMode.Fastest)
            return new FpgaRunSettings(FpgaRunMode.Fastest, port, 0, run.Cycles);
        if (run.Hz is not { } hz || hz <= 0 || hz * 1000 > uint.MaxValue)
            throw new BoardHostException($"A timer run needs a frequency in Hz greater than 0 (0.5, 2, 1000…); got {run.Hz?.ToString(CultureInfo.InvariantCulture) ?? "none"}.");
        return new FpgaRunSettings(FpgaRunMode.Timer, port, (uint)Math.Round(hz * 1000), run.Cycles);
    }

    // The input that clocks the design: the one named, else the first one-bit input named like a clock (ClockPortPolicy,
    // the rule of the editor and of kmila-board).
    private static FpgaSignal ClockOf(NativeFpga fpga, string? name, string origin)
    {
        var inputs = fpga.Ports.Where(p => p.Direction == FpgaDirection.Input).ToList();
        if (name is not null)
            return inputs.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new BoardHostException($"{origin}: the design has no input '{name}'; its inputs are {string.Join(", ", inputs.Select(p => p.Name))}.");
        var bits = inputs.Where(p => fpga.Width(p) == 1).ToList();
        return bits.FirstOrDefault(p => ClockPortPolicy.IsClockPortName(p.Name))
            ?? throw new BoardHostException($"{origin}: the design has no one-bit input named like a clock (clk, clock, sys_clk, clk_i…); " +
                                            $"say which input clocks it (inputs: {string.Join(", ", bits.Select(p => p.Name))}).");
    }

    // The board must keep this very .kbit: its clock port and signal numbers come from it.
    private async Task RequireKeptAsync(byte[] kbit, string name, CancellationToken ct)
    {
        var status = await Session.FpgaStatusAsync(Timeout, ct).ConfigureAwait(false);
        uint crc = Crc32.Compute(kbit);
        if (status.State == FpgaBoardState.Empty)
            throw new BoardHostException($"The board keeps no .kbit: load {name} first.");
        if (status.Crc32 != crc)
            throw new BoardHostException($"The board keeps another .kbit ({status.Size} bytes, CRC32 {status.Crc32:x8}); {name} has CRC32 {crc:x8}: load {name} first.");
    }

    public Task StopAsync(CancellationToken ct = default) => Locked(() => Session.FpgaStopAsync(Timeout, ct), changes: true);

    public Task<BoardFpgaStatus> StatusAsync(byte[]? kbit = null, CancellationToken ct = default) => Locked(async () =>
    {
        var s = await Session.FpgaStatusAsync(Timeout, ct).ConfigureAwait(false);
        bool? mine = kbit is null || s.State == FpgaBoardState.Empty ? null : Crc32.Compute(kbit) == s.Crc32;
        bool ran = !(s.Run.Mode == FpgaRunMode.Timer && s.Run.MilliHz == 0 && s.Cycles == 0);
        return new BoardFpgaStatus(
            (BoardFpgaState)(int)s.State, s.Size, s.Crc32.ToString("x8", CultureInfo.InvariantCulture), mine,
            s.State == FpgaBoardState.Empty || !ran ? null : RunText(s.Run), s.Cycles,
            s.Autorun switch
            {
                FpgaAutorunState.ThisBitstream => "this .kbit",
                FpgaAutorunState.OtherBitstream => "given for another .kbit (no effect until given again)",
                _ => "off",
            },
            s.HeapFree, s.FlashSpace,
            s.Problem == FpgaProblem.None ? null : Messages.DescribeFpgaProblem(s, NativeFpga.Describe));
    }, changes: false);

    private static string RunText(FpgaRunSettings run)
    {
        string limit = run.Cycles == 0 ? "" : $", {run.Cycles} cycles";
        return run.Mode switch
        {
            FpgaRunMode.Timer => string.Create(CultureInfo.InvariantCulture, $"timer at {run.MilliHz / 1000.0} Hz{limit}"),
            FpgaRunMode.Fastest => $"as fast as the board goes{limit}",
            _ => "free (no clock: inputs only)",
        };
    }

    public IReadOnlyList<string> WatchableSignals(byte[] kbit, string name)
    {
        using var fpga = Open(kbit, name);
        return [.. fpga.WatchSignals.Select(s => s.Name)];
    }

    public Task<BoardWatchSample> WatchAsync(byte[] kbit, string name, IReadOnlyList<string>? signals, CancellationToken ct = default) =>
        Locked(async () =>
        {
            await RequireKeptAsync(kbit, name, ct).ConfigureAwait(false);
            List<FpgaWatchSignal> chosen;
            using (var fpga = Open(kbit, name))
            {
                var all = fpga.WatchSignals;
                chosen = signals is null
                    ? [.. all.Where(s => fpga.Ports.Any(p => p.Direction == FpgaDirection.Output && p.Name == s.Name))]
                    : [.. signals.Select(n => all.FirstOrDefault(s => string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase))
                        ?? throw new BoardHostException($"{name} has no port, watch or pin '{n}'; it has {string.Join(", ", all.Select(s => s.Name))}."))];
            }
            var reply = await Session.FpgaWatchAsync([.. chosen.Select(s => s.Number)], Timeout, ct).ConfigureAwait(false);
            return new BoardWatchSample(reply.Cycles,
                [.. reply.Values.Select((v, k) => new BoardWatchValue(chosen[k].Name, FpgaBits.ToText(v.Words, chosen[k].Width)))]);
        }, changes: false);

    public IReadOnlyList<BoardLibraryFile> Library() =>
    [
        new(HardBlockSources.VhdlFile, HardBlockSources.Vhdl, "the board's blocks as VHDL components (use work.kmila_hw.all)"),
        new(HardBlockSources.ModelsFile, HardBlockSources.Models, "their simulation models (only to simulate; the board runs the real blocks)"),
    ];

    private IReadOnlyList<Kmila.Frontend.ImplicitSource>? _implicitSources; // the same texts for the life of the process

    public IReadOnlyList<Kmila.Frontend.ImplicitSource> ImplicitSources() => _implicitSources ??=
        [.. Library().Select(f => new Kmila.Frontend.ImplicitSource(f.FileName, f.Text, $"the board's built-in kmila_hw, KmilaHardware {HardBlockSources.Version}"))];

    public IReadOnlyList<BoardBlockType> BlockTypes() =>
        [.. HardBlocks.All.Select(b => new BoardBlockType(b.Type, b.Summary, [.. b.Pins.Select(p => new BoardBlockPin(p.Role, p.Output))]))];

    // A .kbit read by the native core (the one reader of the format): its ports, watches, pins and blocks, or the core's
    // reason it is not a usable .kbit.
    private static NativeFpga Open(byte[] kbit, string name)
    {
        try
        {
            return NativeFpga.Open(kbit, name);
        }
        catch (KvfpgaException e)
        {
            throw new BoardHostException(e.Message, e);
        }
        catch (DllNotFoundException e)
        {
            throw new BoardHostException(
                $"Reading {name} needs Kmila's virtual FPGA core (kvfpga), which this build of Kmila does not have: it is built " +
                "with CMake and a C++ compiler (macOS: brew install cmake; Debian/Ubuntu: apt install cmake g++). Install them " +
                "and build Kmila again.", e);
        }
    }

    private BoardSession Session =>
        _board?.Session ?? throw new BoardHostException("No board is connected: connect one first (a USB port or a board on the network).");

    // An operation with no result, under the same lock.
    private Task Locked(Func<Task> work, bool changes) => Locked(async () => { await work().ConfigureAwait(false); return true; }, changes);

    // One call at a time on the board; the hardware's own exceptions already say what, where and what to do.
    private async Task<T> Locked<T>(Func<Task<T>> work, bool changes)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            return await work().ConfigureAwait(false);
        }
        catch (Exception e) when (e is BoardException or SecretStoreException or InvalidDataException or IOException or TimeoutException
                                      or UnauthorizedAccessException or KeyNotFoundException)
        {
            throw new BoardHostException(e.Message, e);
        }
        finally
        {
            _gate.Release();
            if (changes) Changed?.Invoke();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync().ConfigureAwait(false);
        _gate.Dispose();
    }
}
