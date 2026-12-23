using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Vanta's own archive indices, built once from the game files and kept on disk
/// (VANTA_GTA6_INDEX, else %LOCALAPPDATA%\Vanta\GTA6\index): one <c>&lt;stem&gt;.json</c> per archive plus the
/// derived tables the features need (see <see cref="IndexBuilder"/>). An index is current while its archive keeps
/// the size and modification time recorded in it.
/// </summary>
public static class IndexStore
{
    public const string FolderVariable = "VANTA_GTA6_INDEX";

    public static string Folder =>
        Environment.GetEnvironmentVariable(FolderVariable) is { Length: > 0 } v
            ? v
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vanta", "GTA6", "index");

    /// <summary>
    /// Index folders imported from an optional dumps folder, after Vanta's own: SIXNG_INDEX, &lt;dumps&gt;\index,
    /// and the older layout &lt;dumps&gt;\..\..\tools\SixNG\work\index. Only existing folders are returned.
    /// </summary>
    public static List<string> ImportDirs(string dumpsDir)
    {
        var list = new List<string>();
        void Add(string p)
        {
            if (string.IsNullOrEmpty(p)) return;
            try { p = Path.GetFullPath(p); } catch (Exception) { return; }
            if (Directory.Exists(p) && !list.Contains(p, StringComparer.OrdinalIgnoreCase)) list.Add(p);
        }
        Add(Environment.GetEnvironmentVariable("SIXNG_INDEX"));
        if (!string.IsNullOrEmpty(dumpsDir))
        {
            Add(Path.Combine(dumpsDir, "index"));
            Add(Path.Combine(dumpsDir, "..", "..", "tools", "SixNG", "work", "index"));
        }
        return list;
    }

    /// <summary>Vanta's own index folder (when it exists), then the imported ones.</summary>
    public static List<string> SearchDirs(string dumpsDir = null)
    {
        var list = new List<string>();
        if (Directory.Exists(Folder)) list.Add(Folder);
        foreach (var d in ImportDirs(dumpsDir ?? Integrations.DumpsDir))
            if (!list.Contains(d, StringComparer.OrdinalIgnoreCase)) list.Add(d);
        return list;
    }

    /// <summary>Path of an index file (an archive index or a derived table), in the first search folder that has it; null if none.</summary>
    public static string Find(string fileName, string dumpsDir = null)
    {
        foreach (var d in SearchDirs(dumpsDir))
        {
            var p = Path.Combine(d, fileName);
            if (File.Exists(p)) return p;
        }
        return null;
    }

    /// <summary>The folder that holds all of <paramref name="fileNames"/>, Vanta's own first; null if none has them all.</summary>
    public static string FindDir(string dumpsDir, params string[] fileNames) =>
        SearchDirs(dumpsDir).FirstOrDefault(d => fileNames.All(f => File.Exists(Path.Combine(d, f))));

    /// <summary>Unix seconds of the last write, as stored in an index.</summary>
    public static long MTime(FileInfo fi) => new DateTimeOffset(fi.LastWriteTimeUtc).ToUnixTimeSeconds();

    /// <summary>Index file name of an archive id ("levels.rpf" -> levels, "data/x/y.rpf" -> data__x__y).</summary>
    public static string Stem(string archiveId)
    {
        string s = archiveId.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase) ? archiveId[..^4] : archiveId;
        return s.Replace("/", "__").Replace("\\", "__");
    }

    public static string IndexPath(string archiveId, string folder = null) => Path.Combine(folder ?? Folder, Stem(archiveId) + ".json");

    /// <summary>Archive id (path relative to the game folder, forward slashes) of an archive file.</summary>
    public static string ArchiveId(string gameDir, string archivePath) =>
        Path.GetRelativePath(gameDir, archivePath).Replace('\\', '/');

    /// <summary>Every .rpf under the game folder, by id.</summary>
    public static List<string> Archives(string gameDir)
    {
        if (string.IsNullOrEmpty(gameDir) || !Directory.Exists(gameDir)) return new List<string>();
        return Directory.EnumerateFiles(gameDir, "*.rpf", SearchOption.AllDirectories)
            .Select(p => ArchiveId(gameDir, p))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Size, modification time and whether names were recovered, read from the start of an index file.</summary>
    public static (long Size, long MTime, bool Names)? ReadHeader(string indexPath)
    {
        if (!File.Exists(indexPath)) return null;
        try
        {
            var buf = new byte[16 << 10];
            int n;
            using (var fs = File.OpenRead(indexPath)) n = fs.Read(buf, 0, buf.Length);
            var reader = new Utf8JsonReader(buf.AsSpan(0, n), isFinalBlock: false, state: default);
            long size = -1, mtime = -1;
            bool names = false;
            while (reader.Read())
            {
                if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1) continue;
                if (reader.ValueTextEquals("entries")) break;
                string prop = reader.GetString();
                if (!reader.Read()) break;
                if (prop == "size" && reader.TokenType == JsonTokenType.Number) size = reader.GetInt64();
                else if (prop == "mtime" && reader.TokenType == JsonTokenType.Number) mtime = reader.GetInt64();
                else if (prop == "names_done") names = reader.TokenType == JsonTokenType.True;
            }
            return size < 0 ? null : (size, mtime, names);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>True when the index of the archive exists, has names and matches the archive on disk.</summary>
    public static bool IsCurrent(string gameDir, string archiveId, string folder = null)
    {
        var fi = new FileInfo(Path.Combine(gameDir ?? "", archiveId));
        if (!fi.Exists) return false;
        return ReadHeader(IndexPath(archiveId, folder)) is { } h && h.Size == fi.Length && h.MTime == MTime(fi) && h.Names;
    }

    /// <summary>
    /// Builds (or resumes) the index of one archive: carving scan, grouping, then the name pass. Stages reported:
    /// "scan" and "names", with done / total.
    /// </summary>
    public static ArchiveIndex Build(string gameDir, string archiveId, Action<string, long, long> progress, CancellationToken cancel, string folder = null)
    {
        folder ??= Folder;
        string path = Path.Combine(gameDir, archiveId);
        var fi = new FileInfo(path);
        if (!fi.Exists) throw new FileNotFoundException("Archive not found.", path);
        string stem = Stem(archiveId);
        long dataStart = DataStart(path);
        var streams = ArchiveScanner.Scan(path, Path.Combine(folder, stem + ".segs"), dataStart, (d, t) => progress?.Invoke("scan", d, t), cancel);
        var ix = new ArchiveIndex
        {
            Archive = archiveId,
            Path = path,
            Size = fi.Length,
            MTime = MTime(fi),
            Entries = ArchiveScanner.Group(streams),
        };
        streams = null;
        ResourceNames.Recover(path, ix, (d, t) => progress?.Invoke("names", d, t), cancel);
        cancel.ThrowIfCancellationRequested();
        ix.Save(IndexPath(archiveId, folder));
        // The segments are only needed to resume an interrupted scan.
        try { Directory.Delete(Path.Combine(folder, stem + ".segs"), recursive: true); } catch (Exception) { }
        return ix;
    }

    /// <summary>First data byte of an RPF9 archive: the end of its header and table (+0x04), 16-byte aligned.</summary>
    public static long DataStart(string archivePath)
    {
        try
        {
            using var fs = File.OpenRead(archivePath);
            Span<byte> h = stackalloc byte[8];
            if (fs.Read(h) < 8) return 0;
            if (h[0] != (byte)'9' || h[1] != (byte)'F' || h[2] != (byte)'P' || h[3] != (byte)'R') return 0;
            long tocEnd = BitConverter.ToUInt32(h.Slice(4));
            return (tocEnd + 15) & ~15L;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
