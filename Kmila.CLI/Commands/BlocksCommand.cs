using Kmila.CLI.Cli;
using Kmila.Frontend;
using Kmila.Shared.Services;

namespace Kmila.CLI.Commands;

/// <summary>
/// Implements <c>kmila blocks</c> — convert between VHDL and the block-editor's
/// workspace JSON, in either direction, with the source language's <see cref="IBlockCodec"/>
/// (<see cref="BlockCodecs"/>): <c>--to-json</c> takes the language from the file's extension;
/// <c>--to-vhdl</c> writes VHDL.
/// </summary>
public static class BlocksCommand
{
    /// <summary>Runs the chosen conversion direction.</summary>
    public static Task<int> RunAsync(string[] args)
    {
        var p = new ArgParser(args, "quiet", "q", "help", "h");
        if (p.Has("help", "h"))
        {
            Console.WriteLine(HelpText.Blocks());
            return Task.FromResult(0);
        }

        var toJson = p.Get("to-json");
        var toVhdl = p.Get("to-vhdl");
        if (string.IsNullOrWhiteSpace(toJson) && string.IsNullOrWhiteSpace(toVhdl))
        {
            Console.Error.WriteLine("kmila blocks: use --to-json <file.vhdl> or --to-vhdl <file.json>.");
            return Task.FromResult(64);
        }

        var outFile = p.Get("output-file", "o");
        string result;
        try
        {
            if (!string.IsNullOrWhiteSpace(toJson))
            {
                var path = Path.GetFullPath(toJson);
                if (!File.Exists(path)) { Console.Error.WriteLine($"kmila blocks: not found: {path}"); return Task.FromResult(1); }
                var language = HdlLanguages.FromPath(path);
                if (language is null || BlockCodecs.For(language) is not { } codec)
                {
                    Console.Error.WriteLine($"kmila blocks: {Path.GetFileName(path)} is not a source of a language with a block editor (supported: {string.Join(", ", HdlLanguages.Supported.Where(l => BlockCodecs.For(l) is not null).SelectMany(l => l.Extensions))})");
                    return Task.FromResult(1);
                }
                result = codec.ToBlocks(File.ReadAllText(path)).WorkspaceJson;
            }
            else
            {
                var path = Path.GetFullPath(toVhdl!);
                if (!File.Exists(path)) { Console.Error.WriteLine($"kmila blocks: not found: {path}"); return Task.FromResult(1); }
                var emitted = BlockCodecs.For(HdlLanguages.Vhdl)!.ToSource(File.ReadAllText(path));
                result = emitted.Source;
                if (emitted.Diagnostics.Count > 0 && !p.Has("quiet", "q"))
                    foreach (var d in emitted.Diagnostics)
                        Console.Error.WriteLine($"[blocks] {d}");
            }
        }
        catch (Exception ex) { CliError.Write("blocks", ex); return Task.FromResult(1); }

        if (string.IsNullOrWhiteSpace(result))
        {
            Console.Error.WriteLine("kmila blocks: conversion produced empty output.");
            return Task.FromResult(1);
        }

        if (string.IsNullOrWhiteSpace(outFile))
        {
            Console.Out.Write(result);
            if (!result.EndsWith('\n')) Console.Out.WriteLine();
        }
        else
        {
            File.WriteAllText(Path.GetFullPath(outFile), result);
            if (!p.Has("quiet", "q")) Console.Error.WriteLine($"[blocks] → {Path.GetFullPath(outFile)}");
        }
        return Task.FromResult(0);
    }
}
