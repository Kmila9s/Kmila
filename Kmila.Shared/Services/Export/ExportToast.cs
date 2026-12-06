namespace Kmila.Shared.Services.Export;

/// <summary>
/// Tells the person where an export went (rule 25): one wording for every «Export…» in the app.
/// </summary>
public static class ExportToast
{
    /// <summary>
    /// Shows the outcome of <paramref name="result"/>. When saved to disk (MAUI) the toast names the
    /// path; when the browser downloaded it, <paramref name="downloaded"/>. When it failed, the
    /// exporter's own reason, or <paramref name="failed"/> when it gave none.
    /// </summary>
    /// <param name="toast">The app's toast service.</param>
    /// <param name="t">The translator, for the shared texts.</param>
    /// <param name="result">What the export service returned.</param>
    /// <param name="downloaded">Already translated: what was downloaded («The project was downloaded»).</param>
    /// <param name="failed">Already translated: what failed, used when the result carries no reason.</param>
    /// <param name="title">Already translated title of the success toast; «Message» when omitted.</param>
    public static void Exported(this KmilaToastService toast, Traductor t, FileExportResult result,
        string downloaded, string? failed = null, string? title = null)
    {
        if (result.Saved)
        {
            toast.Success(result.Path != null ? t.T("COMMON_SAVED_TO_FMT", result.Path) : downloaded,
                title ?? t.T("COMMON_MESSAGE"));
            return;
        }
        toast.Danger(result.Error ?? failed ?? t.T("COMMON_EXPORT_FAILED"), t.T("COMMON_ERROR"), durationMs: 10000);
    }
}
