using Kmila.Shared.Data;
using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Ui;

/// <summary>One FPGA the user can pick: its definition file and what the list shows.</summary>
public sealed record FpgaOption(string Path, string Name, string? Manufacturer, string? Family);

/// <summary>
/// The FPGA the simulation targets (UI1): the list of boards, the board picked and its
/// persistence. Before UI1 this lived inside ProfileMenu, so the board was only restored when
/// the top bar rendered and the Editor and Settings opened the picker through a DOM trick
/// (<c>kmilaOpenFpgaPicker</c>). Now the shell restores the board at start and every
/// <c>FpgaPicker</c> (Editor, Settings) uses this service. The choice itself still lives in
/// <see cref="SelectedFPGA"/>, which the engine and the rest of the app read.
/// </summary>
public sealed class FpgaChoice(
    JSONFileReader files,
    SelectedFPGA selected,
    ApplicationDbContext db,
    ILogger<FpgaChoice> log)
{
    private Task? _loading;
    private List<FpgaOption> _options = [];

    /// <summary>Every board, in file-name order (bundled first, then the user's imported ones).</summary>
    public IReadOnlyList<FpgaOption> Options => _options;

    /// <summary>The manufacturers in <see cref="Options"/>, sorted.</summary>
    public IReadOnlyList<string> Manufacturers { get; private set; } = [];

    /// <summary>The definition file of the board picked, or empty.</summary>
    public string CurrentPath => selected.Path;

    /// <summary>The board picked, or null.</summary>
    public FPGA? Current => selected.FPGA is { Model.Length: > 0 } f ? f : null;

    /// <summary>Loads the list once; later calls wait for the same load.</summary>
    public Task LoadAsync() => _loading ??= LoadCoreAsync();

    /// <summary>Reads the list again (after the user imported or removed a board in Settings).</summary>
    public Task ReloadAsync()
    {
        _loading = null;
        return LoadAsync();
    }

    private async Task LoadCoreAsync()
    {
        var paths = await files.GetFPGAsAsync();
        var list = new List<FpgaOption>(paths.Count);
        foreach (var path in paths)
        {
            // ReadFPGAJsonFileAsync logs its own failure and returns null; the board still
            // appears by file name so it can be picked (and then reports why it cannot load).
            var fpga = await files.ReadFPGAJsonFileAsync(path);
            list.Add(new FpgaOption(path, System.IO.Path.GetFileNameWithoutExtension(path),
                NullIfEmpty(fpga?.Manufacturer), NullIfEmpty(fpga?.Family)));
        }
        _options = list;
        Manufacturers = list.Select(o => o.Manufacturer).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>
    /// Restores the board saved in the settings (<see cref="AppSettings.KEY_FPGA_PATH"/>) when
    /// none is picked yet: <see cref="SelectedFPGA"/> starts empty on every launch.
    /// </summary>
    public async Task RestoreAsync()
    {
        if (Current is not null) return;
        var saved = await db.GetSettingAsync(AppSettings.KEY_FPGA_PATH);
        if (string.IsNullOrWhiteSpace(saved)) return;
        await LoadAsync();
        if (!_options.Any(o => string.Equals(o.Path, saved, StringComparison.OrdinalIgnoreCase)))
        {
            log.LogWarning("[FpgaChoice] the saved FPGA {Path} is no longer in the list of boards; none is selected", saved);
            return;
        }
        var fpga = await files.ReadFPGAJsonFileAsync(saved);
        if (fpga is null)
        {
            log.LogWarning("[FpgaChoice] the saved FPGA {Path} could not be read (see the JSONFileReader entry above); none is selected", saved);
            return;
        }
        selected.SetFPGA(fpga, saved);
    }

    /// <summary>
    /// Picks the board defined in <paramref name="path"/> and saves it for the next launch.
    /// Returns false, with nothing changed, when the definition cannot be read.
    /// </summary>
    public async Task<bool> PickAsync(string path)
    {
        var fpga = await files.ReadFPGAJsonFileAsync(path);
        if (fpga is null) return false;
        selected.SetFPGA(fpga, path);
        await db.SetSettingAsync(AppSettings.KEY_FPGA_PATH, path);
        return true;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
