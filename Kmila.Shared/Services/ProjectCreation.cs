using Kmila.Shared.Models;

namespace Kmila.Shared.Services;

/// <summary>
/// What became of creating a project (from a template in «Nuevo proyecto» or from an example): the
/// new project, the files that could not be written (each with its reason) or, when there is no
/// project, why (rule 25).
/// </summary>
/// <param name="Project">The new project; null when it could not be created.</param>
/// <param name="Error">Why there is no project, in the person's words; null when there is one.</param>
/// <param name="SkippedFiles">«file: reason» for every file that was not written.</param>
/// <param name="LibraryNotRegistered">Why a library template's files, asked to be registered as a
/// library, were not (the project itself was made); null when they were or nobody asked.</param>
public sealed record ProjectCreation(Project? Project, string? Error, IReadOnlyList<string> SkippedFiles,
    string? LibraryNotRegistered = null)
{
    /// <summary>No project, and why.</summary>
    public static ProjectCreation Failed(string error) => new(null, error, Array.Empty<string>());
}
