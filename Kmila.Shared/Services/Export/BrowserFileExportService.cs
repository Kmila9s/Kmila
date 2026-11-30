using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Kmila.Shared.Services.Export;

/// <summary>
/// <see cref="IFileExportService"/> for the browser heads (Kmila.Web and Kmila.Wasm): hands the
/// file to the JS anchor-download helpers (<c>kmilaDownloadText</c> / <c>kmilaDownloadBytes</c>
/// in app.js). A failure is returned with the file name and the reason, and logged (rule 25).
/// </summary>
public sealed class BrowserFileExportService(IJSRuntime js, ILogger<BrowserFileExportService> logger) : IFileExportService
{
    /// <inheritdoc />
    public Task<FileExportResult> SaveTextAsync(ExportCategory category, string fileName, string mime, string content, CancellationToken ct = default) =>
        DownloadAsync("kmilaDownloadText", fileName, mime, content, ct);

    /// <inheritdoc />
    public Task<FileExportResult> SaveBytesAsync(ExportCategory category, string fileName, string mime, byte[] bytes, CancellationToken ct = default) =>
        DownloadAsync("kmilaDownloadBytes", fileName, mime, Convert.ToBase64String(bytes), ct);

    private async Task<FileExportResult> DownloadAsync(string helper, string fileName, string mime, string payload, CancellationToken ct)
    {
        try
        {
            var ok = await js.InvokeAsync<bool>(helper, ct, fileName, mime, payload);
            return ok
                ? FileExportResult.Success(path: null)
                : FileExportResult.Failure($"{fileName}: the browser blocked or cancelled the download.");
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException)
        {
            logger.LogWarning(ex, "[Export] {File} could not be downloaded through {Helper}: {Reason}", fileName, helper, ex.Message);
            return FileExportResult.Failure($"{fileName}: the download could not start ({ex.Message}).");
        }
    }
}
