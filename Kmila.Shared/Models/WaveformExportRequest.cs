namespace Kmila.Shared.Models;

/// <summary>
/// File format for waveform exports. Kept narrow on purpose — extending to
/// PDF later means adding an enum case + a renderer in
/// <see cref="Kmila.Shared.Services.WaveformExporter"/>, no UI churn.
/// </summary>
public enum WaveformExportFormat
{
    /// <summary>Vector SVG output.</summary>
    Svg,
    /// <summary>Raster PNG output.</summary>
    Png
}

/// <summary>
/// Concrete export request bubbled by <c>ExportWaveformModal</c> to the
/// caller (currently <c>WaveformViewer</c>). All times are femtoseconds (since UI2-B4) so
/// the renderer doesn't have to know which scale the user typed in.
/// </summary>
/// <param name="Format">Output format.</param>
/// <param name="PngScale">DPI scale for PNG raster (e.g. 2 = retina). Ignored
/// when <paramref name="Format"/> is SVG.</param>
/// <param name="FromFs">Inclusive start of the export range, fs.</param>
/// <param name="ToFs">Exclusive end of the export range, fs.</param>
/// <param name="PageSpanFs">When non-null, split the range into consecutive
/// pages of this length so a long export stays readable. Each page becomes a
/// separate file with a sequence number suffix.</param>
public record WaveformExportRequest(
    WaveformExportFormat Format,
    int PngScale,
    long FromFs,
    long ToFs,
    long? PageSpanFs);
