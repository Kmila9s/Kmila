using System.Security.Cryptography;
using System.Text;

namespace Kmila.Frontend;

/// <summary>
/// Where a load analyses an <see cref="ImplicitSource"/> from (M16): a file in a folder of the temporary directory named by its
/// content, so two loads of the same source share it and a new version is a new folder. Its name carries the origin
/// (<c>kmila_hw [kmila_hw integrada, KmilaHardware 0.9.0].vhd</c>): every message that names the file names where it comes from.
/// </summary>
internal static class ImplicitSourceFile
{
    private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

    /// <summary>The path of <paramref name="source"/>'s file, written when it is not there yet.</summary>
    /// <exception cref="IOException">It could not be written: the message names the source, its origin and the folder.</exception>
    public static string Write(ImplicitSource source)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(source.Origin + "\n" + source.Text)))[..16];
        string folder = Path.Combine(Path.GetTempPath(), "kmila-implicit", hash);
        string name = $"{Path.GetFileNameWithoutExtension(source.FileName)} [{source.Origin}]{Path.GetExtension(source.FileName)}";
        foreach (char bad in InvalidNameChars) name = name.Replace(bad, '_');
        string path = Path.Combine(folder, name);
        if (File.Exists(path)) return path;
        try
        {
            Directory.CreateDirectory(folder);
            // Written beside it and moved: a load running at the same time never reads half a file.
            string partial = Path.Combine(folder, $".{Guid.NewGuid():N}.partial");
            File.WriteAllText(partial, source.Text);
            File.Move(partial, path, overwrite: true);
            return path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException($"Kmila could not write {source.FileName} of {source.Origin} to \"{folder}\" ({ex.Message}), so the designs " +
                                  "that use it cannot load: check that the temporary directory can be written", ex);
        }
    }
}
