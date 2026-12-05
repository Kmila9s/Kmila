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
        services.AddScoped<ProblemsList>();
        services.AddScoped<SimulationControl>();
        services.AddScoped<EditorSelection>();
        services.AddScoped<EditorUiState>();
        // The old bottom dock, until the timeline replaces it in this same stage (UI1-D).
        services.AddScoped<EditorDockState>();
        services.AddScoped<FpgaChoice>();
        services.AddScoped<LanguageChoice>();
        return services;
    }
}
