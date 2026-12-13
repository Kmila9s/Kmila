using Kmila.Shared.Models;
using Kmila.Shared.Repositories;
using Microsoft.Extensions.Logging;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// Saved simulation configurations as the editor uses them (UI1): list, save the current
/// settings, load one into <see cref="SimulationParameters"/> and the target FPGA, delete.
/// Before UI1 the "apply a configuration" steps were written three times (the old
/// ConfigurationsPill and two copies in the editor page for the pending sample configuration);
/// now <see cref="ApplyAsync"/> is the only copy. Storage stays in <see cref="ConfigurationService"/>.
/// </summary>
public sealed class SimulationConfigurations(
    ConfigurationService store,
    SimulationParameters sim,
    SelectedFPGA fpga,
    JSONFileReader json,
    BuildLog log,
    Traductor t,
    ILogger<SimulationConfigurations> logger)
{
    /// <summary>Why the last save, load or delete failed (as <see cref="ConfigurationService"/> wrote it).</summary>
    public string LastError => store.LastError;

    /// <summary>Raised after a configuration was saved or deleted.</summary>
    public event Action? Changed
    {
        add => store.OnConfigurationsChanged += value;
        remove => store.OnConfigurationsChanged -= value;
    }

    /// <summary>The names of the saved configurations.</summary>
    public async Task<IReadOnlyList<string>> NamesAsync() => await store.GetConfigurationNamesAsync() ?? [];

    /// <summary>Saves the current duration, stimuli and FPGA as <paramref name="name"/>.</summary>
    public async Task<bool> SaveCurrentAsync(string name)
    {
        var config = ConfigurationService.CreateConfiguration(
            name,
            description: null,
            fpga: fpga.FPGA,
            fpgaPath: fpga.Path ?? string.Empty,
            timeValue: sim.Time,
            timeScale: sim.Scale.ToString(),
            portMoments: sim.GetPortMomentsForRun());
        var ok = await store.SaveConfigurationAsync(config);
        if (ok) sim.MarkSaved(name);
        return ok;
    }

    /// <summary>Loads the saved configuration <paramref name="name"/> and applies it. False when it cannot be read (see <see cref="LastError"/>).</summary>
    public async Task<bool> LoadAsync(string name)
    {
        var config = await store.LoadConfigurationAsync(name);
        if (config == null) return false;
        await ApplyAsync(config, name);
        return true;
    }

    /// <summary>Deletes the saved configuration <paramref name="name"/>; the current settings stay.</summary>
    public async Task<bool> DeleteAsync(string name)
    {
        var ok = await store.DeleteConfigurationAsync(name);
        if (ok && string.Equals(sim.LoadedName, name, StringComparison.Ordinal)) sim.ClearLoaded();
        return ok;
    }

    /// <summary>
    /// Puts <paramref name="config"/>'s duration, stimuli and FPGA into the current settings and
    /// records it as loaded under <paramref name="name"/>. An FPGA description that cannot be
    /// read keeps the current FPGA and says so in the build log, with the file it tried.
    /// </summary>
    public async Task ApplyAsync(KmilaConfiguration config, string name)
    {
        if (config.Time != null)
        {
            sim.SetTime(config.Time.Value);
            if (Enum.TryParse<TimeScale>(config.Time.Scale, out var scale)) sim.SetScale(scale);
        }
        sim.ReplacePortMoments(config.PortMoments);

        if (config.FPGA != null && !string.IsNullOrEmpty(config.FPGA.Path))
        {
            // ReadFPGAJsonFileAsync logs why it could not read the description and returns null.
            var device = await json.ReadFPGAJsonFileAsync(config.FPGA.Path);
            if (device != null) fpga.SetFPGA(device, config.FPGA.Path);
            else
            {
                logger.LogWarning("[SimulationConfigurations] configuration {Name}: the FPGA description {Path} could not be read; the current FPGA stays", name, config.FPGA.Path);
                log.Warn(t.T("ED_CONFIG_FPGA_MISSING_FMT", name, config.FPGA.Path));
            }
        }

        sim.MarkLoaded(name);
    }
}
