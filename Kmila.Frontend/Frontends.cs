namespace Kmila.Frontend;

/// <summary>Resolves the <see cref="IHdlFrontend"/> for a language or a set of files, from <see cref="HdlRegistry.Default"/>.</summary>
public static class Frontends
{
    /// <inheritdoc cref="HdlRegistry.For(HdlLanguage)"/>
    public static IHdlFrontend For(HdlLanguage language) => HdlRegistry.Default.For(language);

    /// <inheritdoc cref="HdlRegistry.For(Interpreter.Ir.IrDesign)"/>
    public static IHdlFrontend For(Interpreter.Ir.IrDesign design) => HdlRegistry.Default.For(design);

    /// <inheritdoc cref="HdlRegistry.ForPath"/>
    public static IHdlFrontend ForPath(string path) => HdlRegistry.Default.ForPath(path);

    /// <inheritdoc cref="HdlRegistry.ForSources"/>
    public static IHdlFrontend ForSources(IEnumerable<string> paths) => HdlRegistry.Default.ForSources(paths);
}
