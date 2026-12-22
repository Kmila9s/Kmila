using Microsoft.Extensions.DependencyInjection;

namespace Kmila.Shared.Services.Ui;

/// <summary>
/// Registers the interface services of UI1 the same way in the three hosts (Web, Wasm, MAUI).
/// They are scoped everywhere because they talk to the page through <see cref="SafeJs"/>, which
/// is scoped; MAUI has a single BlazorWebView scope, so there they live as long as the app.
/// </summary>
public static class UiServiceCollectionExtensions
{
    public static IServiceCollection AddKmilaUi(this IServiceCollection services)
    {
        services.AddScoped<UserPreferences>();
        services.AddScoped<ThemeState>();
        services.AddScoped<UiModeState>();
        services.AddScoped<WaveStyleState>();
        services.AddScoped<ReadingModeState>();
        services.AddScoped<ProblemsList>();
        services.AddSingleton<EngineRunOwner>();
        services.AddScoped<SimulationControl>();
        services.AddScoped<EditorSelection>();
        services.AddScoped<EditorUiState>();
        services.AddSingleton(Workbench.WorkbenchPanelRegistry.CreateDefault());
        services.AddScoped<Workbench.ProjectLayoutStore>();
        services.AddScoped<Workbench.WorkbenchNamedLayouts>();
        services.AddScoped<Workbench.WorkbenchState>();
        services.AddScoped<SimulationConfigurations>();
        services.AddScoped<FpgaChoice>();
        services.AddScoped<LanguageChoice>();
        services.AddScoped<Export.ProjectBundleExport>();
        // UI2-F3: one per process; the band, Settings and the editor meet the agents through it (only Kmila.Web serves them).
        services.AddSingleton<Agents.AgentBridge>();
        return services;
    }
}
