namespace Kmila.Shared.Services.Files;

/// <summary>
/// How a project file on disk stands against Kmila (UI2-F, user decision 2026-12-21): like git, three versions
/// are compared — the base (the copy Kmila saved or accepted last, kept in the database), the disk and Kmila's
/// own (the editor's buffer, or the base when the file is not open). Nothing is applied by itself: the user
/// decides which version stays, so Kmila never drops a change made by an agent or another editor, and the
/// other way round.
/// </summary>
public enum DiskSyncState
{
    /// <summary>The disk holds the base: nothing to decide.</summary>
    UpToDate,
    /// <summary>The disk changed and Kmila did not: take the disk's or keep Kmila's.</summary>
    ChangedOutside,
    /// <summary>Both changed: take one, or combine them.</summary>
    Conflict,
    /// <summary>The project lists the file but the disk no longer has it: restore it or remove it from the project.</summary>
    DeletedOutside,
    /// <summary>A file on disk the project does not list: add it to the project or ignore it.</summary>
    NewOutside,
}

/// <summary>A file whose disk version differs from Kmila's, with the texts for the diff.</summary>
/// <param name="RelativePath">Path from the project folder, with '/' separators (<see cref="Models.ProjectFile.RelativePath"/>).</param>
/// <param name="FileId">The project's row of the file; null for <see cref="DiskSyncState.NewOutside"/>.</param>
/// <param name="State">How it differs.</param>
/// <param name="BaseText">The copy Kmila saved last; null when the project does not list the file.</param>
/// <param name="DiskText">The file on disk; null when it is missing.</param>
/// <param name="KmilaText">Kmila's unsaved text of the open file; null when it has none.</param>
public sealed record ExternalChange(string RelativePath, int? FileId, DiskSyncState State, string? BaseText, string? DiskText,
    string? KmilaText = null)
{
    /// <summary>Kmila's version: its unsaved text, or the last save.</summary>
    public string? Mine => KmilaText ?? BaseText;

    /// <summary>Whether the disk holds what an agent wrote through Kmila (UI2-F3): the change shows marked «Agent».</summary>
    public bool ByAgent { get; init; }
}

/// <summary>The one rule that names a listed file's <see cref="DiskSyncState"/> from its three versions.</summary>
public static class DiskSyncClassifier
{
    /// <summary>
    /// Classifies a file the project lists. <paramref name="diskText"/> is null when the disk does not have it,
    /// and <paramref name="kmilaText"/> null when Kmila holds no edit of its own (not open, or open unchanged).
    /// The same edit on both sides (an agent wrote what the user typed) is not a conflict to decide.
    /// </summary>
    public static DiskSyncState Classify(string baseText, string? diskText, string? kmilaText)
    {
        if (diskText is null) return DiskSyncState.DeletedOutside;
        if (string.Equals(diskText, baseText, StringComparison.Ordinal)) return DiskSyncState.UpToDate;
        bool conflict = kmilaText is not null && !string.Equals(kmilaText, baseText, StringComparison.Ordinal)
                        && !string.Equals(kmilaText, diskText, StringComparison.Ordinal);
        return conflict ? DiskSyncState.Conflict : DiskSyncState.ChangedOutside;
    }
}

/// <summary>What the user chose for a file that differs (UI2-F).</summary>
public enum ExternalResolution
{
    /// <summary>The disk's version stays and becomes Kmila's (changed outside, conflict).</summary>
    UseDisk,
    /// <summary>Kmila's version is written over the disk's, or restores a file deleted outside.</summary>
    KeepKmila,
    /// <summary>The text the user combined in the diff is written and kept.</summary>
    Combine,
    /// <summary>A file deleted outside Kmila leaves the project too.</summary>
    RemoveFromProject,
    /// <summary>A file added outside Kmila joins the project.</summary>
    AddToProject,
    /// <summary>A file added outside Kmila stays out of the project (until the project is opened again).</summary>
    Ignore,
}

/// <summary>A choice for one file: <paramref name="Combined"/> is the text of <see cref="ExternalResolution.Combine"/>.</summary>
public sealed record ExternalResolutionRequest(ExternalChange Change, ExternalResolution Resolution, string? Combined);

/// <summary>The outcome of a save that checks the disk first (UI2-F).</summary>
/// <param name="Ok">Whether the text was written.</param>
/// <param name="Stopped">When the disk no longer held Kmila's last save: what is there; nothing was written.</param>
public sealed record SaveResult(bool Ok, ExternalChange? Stopped = null);
