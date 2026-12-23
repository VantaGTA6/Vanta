using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>What a derived index step gets: the game and index folders, the archive indices, progress and cancel.</summary>
public sealed class IndexContext
{
    readonly ConcurrentDictionary<string, ArchiveIndex> _loaded = new(StringComparer.OrdinalIgnoreCase);

    public string GameDir { get; init; }
    public string Folder { get; init; }
    public CancellationToken Cancel { get; init; }
    /// <summary>(stage text, done, total).</summary>
    public Action<string, long, long> Progress { get; init; }

    /// <summary>Path of an archive in the game folder.</summary>
    public string ArchivePath(string archiveId) => Path.Combine(GameDir, archiveId);

    /// <summary>The index of an archive (built by the archive pass before any step runs), loaded once.</summary>
    public ArchiveIndex Index(string archiveId) =>
        _loaded.GetOrAdd(archiveId, id => File.Exists(IndexStore.IndexPath(id, Folder)) ? ArchiveIndex.Load(IndexStore.IndexPath(id, Folder)) : null);

    /// <summary>Forgets the loaded indices except <paramref name="keep"/> (a large archive's index takes hundreds of MB).</summary>
    public void Release(IEnumerable<string> keep)
    {
        var set = new HashSet<string>(keep, StringComparer.OrdinalIgnoreCase);
        foreach (var id in _loaded.Keys.Where(k => !set.Contains(k)).ToList()) _loaded.TryRemove(id, out _);
    }

    public string OutputPath(string fileName) => Path.Combine(Folder, fileName);

    public void Report(string stage, long done, long total) => Progress?.Invoke(stage, done, total);
}

/// <summary>A table built from the archive indices (and the game files) into the index folder.</summary>
public interface IIndexStep
{
    /// <summary>Short name shown while it builds ("ped model table").</summary>
    string Name { get; }

    /// <summary>File it writes in the index folder; the step is current while that file is newer than its inputs.</summary>
    string Output { get; }

    /// <summary>Archive ids whose index it reads (built first).</summary>
    IReadOnlyList<string> Archives { get; }

    void Build(IndexContext ctx);
}

/// <summary>
/// The one-time "Build index" of the setup: the archive index of every .rpf in the game folder (most useful first),
/// then each derived table in <see cref="Steps"/>. Everything is resumable: a finished archive or table that is
/// still current is skipped, and an interrupted archive scan continues from its saved segments.
/// </summary>
public static class IndexBuilder
{
    /// <summary>Archives indexed first (the features need these); every other .rpf follows.</summary>
    public static readonly string[] Priority =
    {
        "common.rpf", "data.rpf", "textures.rpf", "packs.rpf", "pack/story000/story000.rpf", "shaders.rpf", "levels.rpf", "anim.rpf",
    };

    /// <summary>The derived tables, in build order.</summary>
    public static readonly List<IIndexStep> Steps = new(Ped.PedTables.Steps)
    {
        new Names.NamesStep(),
        new Materials.ShaderEffectsStep(),
        new Map.Build.MapDataStep(),
        new Anim.ClipDictionaryStep("anim.rpf"),
        new Anim.ClipDictionaryStep("levels.rpf"),
        new Anim.CutsceneCatalogStep(), new Audio.AudioBankStep(),
    };

    public sealed record Status(int ArchivesTotal, int ArchivesCurrent, int StepsTotal, int StepsCurrent, IReadOnlyList<string> Missing)
    {
        public bool Complete => ArchivesCurrent == ArchivesTotal && StepsCurrent == StepsTotal;
    }

    /// <summary>All archives to index, priority ones first.</summary>
    public static List<string> ArchiveOrder(string gameDir)
    {
        var all = IndexStore.Archives(gameDir);
        var first = Priority.Where(p => all.Contains(p, StringComparer.OrdinalIgnoreCase)).ToList();
        return first.Concat(all.Where(a => !first.Contains(a, StringComparer.OrdinalIgnoreCase))).ToList();
    }

    static DateTime Stamp(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;

    /// <summary>True when the step's output exists and is newer than the index of every archive it reads.</summary>
    public static bool StepCurrent(IIndexStep step, string gameDir, string folder = null)
    {
        folder ??= IndexStore.Folder;
        var output = Path.Combine(folder, step.Output);
        if (!File.Exists(output)) return false;
        foreach (var a in step.Archives)
        {
            if (!File.Exists(Path.Combine(gameDir, a))) continue;
            if (!IndexStore.IsCurrent(gameDir, a, folder) || Stamp(IndexStore.IndexPath(a, folder)) > Stamp(output)) return false;
        }
        return true;
    }

    public static Status GetStatus(string gameDir, string folder = null)
    {
        folder ??= IndexStore.Folder;
        var missing = new List<string>();
        var archives = ArchiveOrder(gameDir);
        int current = 0;
        foreach (var a in archives)
        {
            if (IndexStore.IsCurrent(gameDir, a, folder)) current++;
            else missing.Add(a);
        }
        int steps = 0;
        foreach (var s in Steps)
        {
            if (StepCurrent(s, gameDir, folder)) steps++;
            else missing.Add(s.Name);
        }
        return new Status(archives.Count, current, Steps.Count, steps, missing);
    }

    /// <summary>
    /// Builds what is missing. <paramref name="progress"/> gets (what, done, total); <paramref name="log"/> one line per
    /// finished or failed part. A failing step is logged and the others still run; cancelling stops at once.
    /// </summary>
    public static void Build(string gameDir, Action<string, long, long> progress, Action<string> log, CancellationToken cancel, string folder = null, IReadOnlyList<string> onlyArchives = null)
    {
        folder ??= IndexStore.Folder;
        Directory.CreateDirectory(folder);
        var archives = onlyArchives?.ToList() ?? ArchiveOrder(gameDir);
        for (int i = 0; i < archives.Count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            string a = archives[i];
            if (IndexStore.IsCurrent(gameDir, a, folder)) continue;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string label = $"[{i + 1}/{archives.Count}] {a}";
            try
            {
                var ix = IndexStore.Build(gameDir, a, (stage, d, t) => progress?.Invoke($"{label}: {stage}", d, t), cancel, folder);
                log?.Invoke($"{a}: {ix.Entries.Count:N0} entries, {ix.Entries.Count(e => e.Name != null):N0} named ({sw.Elapsed.TotalSeconds:F0} s)");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                log?.Invoke($"{a}: failed: {ex.Message}");
            }
        }
        var ctx = new IndexContext { GameDir = gameDir, Folder = folder, Cancel = cancel, Progress = progress };
        foreach (var step in Steps)
        {
            cancel.ThrowIfCancellationRequested();
            if (StepCurrent(step, gameDir, folder)) continue;
            var missingInput = step.Archives.Where(x => File.Exists(Path.Combine(gameDir, x)) && !IndexStore.IsCurrent(gameDir, x, folder)).ToList();
            if (missingInput.Count > 0)
            {
                log?.Invoke($"{step.Name}: skipped, needs the index of {string.Join(", ", missingInput)}");
                continue;
            }
            ctx.Release(step.Archives);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                progress?.Invoke(step.Name, 0, 1);
                step.Build(ctx);
                log?.Invoke($"{step.Name}: done ({sw.Elapsed.TotalSeconds:F0} s)");
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                log?.Invoke($"{step.Name}: failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }
}
