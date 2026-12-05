namespace Kmila.Services;

/// <summary>
/// Opens Kmila.Shared content shipped inside the app package (Resources/Raw): one rule for every
/// catalog. A missing file raises a <see cref="FileNotFoundException"/> that names the content and
/// its path; any other error reaches the catalog unchanged, which reports it (v3.2.5 H, rule 25).
/// </summary>
internal static class PackagedContent
{
    /// <summary>Opens <paramref name="path"/> from the package; <paramref name="what"/> names it in the error ("Lesson asset").</summary>
    public static async Task<Stream> OpenAsync(string path, string what)
    {
        try
        {
            return await FileSystem.OpenAppPackageFileAsync(path);
        }
        catch (FileNotFoundException ex)
        {
            throw new FileNotFoundException($"{what} not found in the app package: {path}", path, ex);
        }
    }
}
