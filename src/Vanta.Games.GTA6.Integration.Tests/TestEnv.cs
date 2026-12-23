using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Vanta.Games.GTA6.RPF9;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests;

/// <summary>
/// Game, dump and fixture paths. Each one comes from an environment variable, or else from the
/// git-ignored file <c>TestEnv.local.json</c> next to this file (same keys). A missing path turns the test into a Skip.
/// </summary>
public static class TestEnv
{
    static readonly Lazy<Dictionary<string, string>> LocalSettings = new(() => LoadLocal());

    static Dictionary<string, string> LoadLocal([CallerFilePath] string self = "")
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var file = Path.Combine(Path.GetDirectoryName(self)!, "TestEnv.local.json");
        if (!File.Exists(file)) return map;
        foreach (var p in JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.String) map[p.Name] = p.Value.GetString()!;
        return map;
    }

    /// <summary>Value of an environment variable, or of the same key in TestEnv.local.json, or "".</summary>
    public static string Setting(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v
        : LocalSettings.Value.TryGetValue(name, out var l) ? l : "";

    /// <summary>Repository root (two folders above this project).</summary>
    public static string RepoRoot { get; } = FindRepoRoot();

    static string FindRepoRoot([CallerFilePath] string self = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(self)!, "..", ".."));

    public static string GameDir => Setting("GTA6_GAME_DIR");

    public static string DumpsDir => Setting("SIXNG_DUMPS");

    public static bool HasGame => GameDir.Length > 0 && Directory.Exists(GameDir);

    /// <summary>Teste sem jogo presente vira Skip, não falha.</summary>
    public static void RequireGame() =>
        Xunit.Skip.IfNot(HasGame, "Game folder not found (set GTA6_GAME_DIR).");

    public static void RequireDumps() =>
        Xunit.Skip.IfNot(DumpsDir.Length > 0 && Directory.Exists(DumpsDir), "Imported dumps not found (set SIXNG_DUMPS).");

    /// <summary>
    /// Folder of the reference fixtures for the test file that calls it. These fixtures hold data generated from the
    /// game files, so they are not distributed: they live in a git-ignored <c>Data</c> folder next to the test file,
    /// or under <c>VANTA_TEST_FIXTURES\&lt;Feature&gt;</c>. Without them the test is skipped.
    /// </summary>
    public static string FixtureDir([CallerFilePath] string callerFile = "")
    {
        var featureDir = Path.GetDirectoryName(callerFile)!;
        var local = Path.Combine(featureDir, "Data");
        if (Directory.Exists(local)) return local;
        var root = Setting("VANTA_TEST_FIXTURES");
        if (root.Length > 0)
        {
            var alt = Path.Combine(root, Path.GetFileName(featureDir));
            if (Directory.Exists(alt)) return alt;
        }
        Xunit.Skip.If(true, $"Game-derived fixtures are not distributed: put them in '{local}' or set VANTA_TEST_FIXTURES.");
        return local;
    }

    static readonly ConcurrentDictionary<string, Rpf9File> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Abre (e guarda em cache) um .rpf/.ttpf relativo à pasta do jogo.</summary>
    public static Rpf9File OpenArchive(string relPath)
    {
        RequireGame();
        return Cache.GetOrAdd(relPath, rel =>
        {
            var full = Path.Combine(GameDir, rel);
            Xunit.Skip.IfNot(File.Exists(full), $"Arquivo ausente: {full}");
            var f = new Rpf9File(full, rel) { IsConsoleTiled = true };
            f.ReadStructure();
            return f;
        });
    }

    /// <summary>Procura um .ttpf pelo nome dentro de data\ttdb.</summary>
    public static string FindTtpf(string name)
    {
        RequireGame();
        var root = Path.Combine(GameDir, "data", "ttdb");
        Xunit.Skip.IfNot(Directory.Exists(root), $"Pasta ausente: {root}");
        foreach (var f in Directory.EnumerateFiles(root, name + ".ttpf", SearchOption.AllDirectories))
            return Path.GetRelativePath(GameDir, f);
        throw new FileNotFoundException($"{name}.ttpf não encontrado em {root}");
    }
}
