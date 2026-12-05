namespace Kmila.Shared.Components.EditorParts;

/// <summary>
/// Which entities the design tree and the Circuit view show: those of the built (main) file,
/// those of every project file, the design with its components inlined, or what the imported
/// libraries publish (no entities: a list of their symbols).
/// </summary>
public enum EntityScope { MainFile, AllProjectFiles, Libraries, Flattened }
