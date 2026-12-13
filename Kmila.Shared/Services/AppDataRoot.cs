namespace Kmila.Shared.Services;

/// <summary>
/// The folder where Kmila keeps everything it saves on this platform: projects (under
/// <c>Projects/</c>), user assets, the desktop web host's database. One answer for every caller.
/// </summary>
public static class AppDataRoot
{
    /// <summary>
    /// Environment variable that sets the data folder of Kmila.Web and the CLI (a relative path is taken from the
    /// current directory). Unset or empty: the platform's application-data folder.
    /// </summary>
    public const string DataDirVariable = "KMILA_DATA_DIR";

    /// <summary>
    /// <list type="bullet">
    /// <item><description>MAUI (Windows, macOS, Android, iOS): <c>FileSystem.AppDataDirectory</c>, which follows the app's sandbox container.</description></item>
    /// <item><description>Blazor WebAssembly: <c>/kmila</c> in MEMFS, which <c>BrowserFsSync</c> keeps in OPFS between reloads.</description></item>
    /// <item><description>Kmila.Web and the CLI: <c>KmilaData</c> under the user's application-data folder
    /// (macOS <c>~/Library/Application Support</c>, Linux <c>~/.config</c>, Windows <c>%APPDATA%</c>), or the folder
    /// <see cref="DataDirVariable"/> names. On macOS a temporary <c>HOME</c> alone does not move that folder, so test
    /// instances name it explicitly (P13 of the UI queue).</description></item>
    /// </list>
    /// </summary>
    public static string Resolve()
    {
#if WINDOWS || MACCATALYST || ANDROID || IOS
        return Microsoft.Maui.Storage.FileSystem.AppDataDirectory;
#else
        if (OperatingSystem.IsBrowser()) return "/kmila";
        if (System.Environment.GetEnvironmentVariable(DataDirVariable) is { Length: > 0 } dir) return Path.GetFullPath(dir);
        return Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
            "KmilaData");
#endif
    }

    /// <summary>The folder that holds one sub-folder per project.</summary>
    public static string Projects() => Path.Combine(Resolve(), "Projects");
}
