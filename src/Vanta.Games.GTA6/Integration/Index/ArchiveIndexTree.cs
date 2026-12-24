using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Explorer tree from an archive index (<c>&lt;stem&gt;.json</c>, see <see cref="IndexStore"/>): every carved entry
/// with the name recovered from it, grouped in folders by resource type (dr, ft, dd, txd ...). Replaces the quick
/// built-in carving, which only scans the first 64 MB of an archive and stops at 256 entries. The entry offset is the
/// resource offset that <see cref="Rpf9File.LoadResourceSegments"/> takes, so models open and export as before.
/// Clip dictionaries listed in the archive's <c>&lt;stem&gt;.clipdicts.json</c> go to their own folder as .ycd9 entries,
/// which the Explorer and the Animation Viewer open. Vanta's own index folder is searched first, then any imported index
/// folder. No index for an archive: falls back to <paramref name="fallback"/> and then to the built-in carving.
/// </summary>
public sealed class ArchiveIndexTree : IRpf9TocProvider
{
    readonly IReadOnlyList<string> _dirs;
    readonly IRpf9TocProvider _fallback;

    public ArchiveIndexTree(IReadOnlyList<string> indexDirs, IRpf9TocProvider fallback)
    {
        _dirs = indexDirs ?? Array.Empty<string>();
        _fallback = fallback;
    }

    string FindFile(Rpf9File archive)
    {
        foreach (var dir in _dirs)
        {
            foreach (var stem in new[] { IndexStore.Stem(archive.Path ?? archive.Name), Path.GetFileNameWithoutExtension(archive.Name) })
            {
                var p = Path.Combine(dir, stem + ".json");
                if (File.Exists(p)) return p;
            }
        }
        return null;
    }

    const string ClipFolder = "clip dictionaries (ycd)";
    const string BankFolder = "audio banks (awc)";

    static string FolderFor(string rtype, string kind) => rtype switch
    {
        "dr" => "drawables (ydr)",
        "ft" => "fragments (yft)",
        "dd" => "drawable dictionaries (ydd)",
        "txd" => "texture dictionaries (ytd)",
        "bn" => "bounds (ybn)",
        _ => kind switch
        {
            "pso" => "pso",
            "rbf" => "rbf",
            "resource" => "resources (sem tipo)",
            "rageobj" => "resources (outros)",
            _ => "outros",
        },
    };

    static string ExtFor(string rtype, string kind, string ext) => rtype switch
    {
        "dr" => ".ydr",
        "ft" => ".yft",
        "dd" => ".ydd",
        "txd" => ".ytd",
        "bn" => ".ybn",
        _ => kind == "rageobj" ? ".rsc.bin" : "." + (string.IsNullOrEmpty(ext) ? "bin" : ext),
    };

    public bool TryReadToc(Rpf9File archive, BinaryReader br, Rpf9DirectoryEntry root)
    {
        if (AddVideos(archive, root))
            return true;
        string path = FindFile(archive);
        if (path == null)
            return _fallback?.TryReadToc(archive, br, root) ?? false;

        List<(long Off, long CSize, long USize, string Kind, string Ext, string Name, string RType)> entries;
        try
        {
            entries = Read(path, archive);
        }
        catch
        {
            return _fallback?.TryReadToc(archive, br, root) ?? false;
        }
        if (entries.Count == 0)
            return _fallback?.TryReadToc(archive, br, root) ?? false;

        // Clip dictionaries are named by their own table (see ClipDictionaryIndex), next to the archive index.
        var clips = new Dictionary<long, Anim.IndexedClipDictionary>();
        string clipName = Path.GetFileNameWithoutExtension(path) + ".clipdicts.json";
        string clipTable = new[] { Path.GetDirectoryName(path)! }.Concat(_dirs).Select(d => Path.Combine(d, clipName)).FirstOrDefault(File.Exists);
        if (clipTable != null)
        {
            try
            {
                foreach (var d in Anim.ClipDictionaryIndex.Load(clipTable)) clips[d.Offset] = d;
            }
            catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException) { }
        }

        var folders = new Dictionary<string, Rpf9DirectoryEntry>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            clips.TryGetValue(e.Off, out var clipDict);
            string folder = clipDict != null ? ClipFolder : FolderFor(e.RType, e.Kind);
            if (!folders.TryGetValue(folder, out var dir))
            {
                dir = new Rpf9DirectoryEntry { Archive = archive, Parent = root, Name = folder, Path = root.Path + "\\" + folder };
                folders[folder] = dir;
                root.Directories.Add(dir);
                archive.AllEntries.Add(dir);
            }
            if (clipDict != null)
            {
                // The clip loader takes the resource at entry offset + 0x10 (the table-of-contents convention of .ycd9).
                string cname = clipDict.Name + ".ycd9";
                var ce = new Rpf9FileEntry
                {
                    Archive = archive,
                    Parent = dir,
                    Name = cname,
                    Path = dir.Path + "\\" + cname,
                    Offset = (ulong)(e.Off - 0x10),
                    Size = clipDict.Span,
                    UncompressedSize = (uint)Math.Min(e.USize, uint.MaxValue),
                    IsCompressed = true,
                    IsResource = true,
                };
                dir.Files.Add(ce);
                archive.AllEntries.Add(ce);
                continue;
            }
            string baseName = string.IsNullOrEmpty(e.Name) ? $"{e.RType ?? e.Kind}_0x{e.Off:X}" : e.Name;
            string name = baseName + ExtFor(e.RType, e.Kind, e.Ext);
            var fe = new Rpf9FileEntry
            {
                Archive = archive,
                Parent = dir,
                Name = name,
                Path = dir.Path + "\\" + name,
                Offset = (ulong)e.Off,
                Size = e.CSize,
                UncompressedSize = (uint)Math.Min(e.USize, uint.MaxValue),
                IsCompressed = true,
                IsResource = e.Kind == "rageobj",
            };
            dir.Files.Add(fe);
            archive.AllEntries.Add(fe);
        }
        AddBanks(path, archive, root);
        return true;
    }

    /// <summary>The videos of an archive that holds nothing else (movies.rpf): they are stored as they are.</summary>
    static bool AddVideos(Rpf9File archive, Rpf9DirectoryEntry root)
    {
        if (!string.Equals(archive.Name, "movies.rpf", StringComparison.OrdinalIgnoreCase)) return false;
        string file = archive.GetPhysicalFilePath();
        if (!File.Exists(file)) return false;
        List<Vanta.Core.Engine.VideoItem> videos;
        try
        {
            using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1);
            videos = Video.BinkFiles.Scan(s, "movies.rpf");
        }
        catch (IOException) { return false; }
        foreach (var v in videos)
        {
            var entry = new Rpf9FileEntry
            {
                Archive = archive, Parent = root, Name = v.Name, Path = root.Path + "\\" + v.Name, Offset = (ulong)v.Offset, Size = v.Size,
                UncompressedSize = (uint)Math.Min(v.Size, uint.MaxValue),
            };
            root.Files.Add(entry);
            archive.AllEntries.Add(entry);
        }
        return videos.Count > 0;
    }

    /// <summary>Audio banks, from their own table next to the archive index (see <see cref="Audio.AudioBankIndex"/>).</summary>
    void AddBanks(string indexPath, Rpf9File archive, Rpf9DirectoryEntry root)
    {
        string table = Path.GetFileNameWithoutExtension(indexPath) + ".audiobanks.json";
        string path = new[] { Path.GetDirectoryName(indexPath)! }.Concat(_dirs).Select(d => Path.Combine(d, table)).FirstOrDefault(File.Exists);
        if (path == null) return;
        List<(long Offset, long Size)> banks;
        try
        {
            banks = Audio.AudioBankIndex.Load(path);
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return;
        }
        if (banks.Count == 0) return;
        var dir = new Rpf9DirectoryEntry { Archive = archive, Parent = root, Name = BankFolder, Path = root.Path + "\\" + BankFolder };
        root.Directories.Add(dir);
        archive.AllEntries.Add(dir);
        foreach (var (offset, size) in banks)
        {
            string name = $"bank_0x{offset:X}.awc";
            var entry = new Rpf9FileEntry
            {
                Archive = archive,
                Parent = dir,
                Name = name,
                Path = dir.Path + "\\" + name,
                Offset = (ulong)offset,
                Size = size,
                UncompressedSize = (uint)Math.Min(size, uint.MaxValue),
            };
            dir.Files.Add(entry);
            archive.AllEntries.Add(entry);
        }
    }

    static bool SameArchive(string id, Rpf9File archive)
    {
        string a = id.Replace('\\', '/');
        return string.Equals(a, archive.Name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, (archive.Path ?? "").Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Streams the "entries" array (levels.json is ~100 MB).</summary>
    static List<(long, long, long, string, string, string, string)> Read(string path, Rpf9File archive)
    {
        var bytes = Toc.JsonTocProvider.ReadUtf8(path);
        var reader = new Utf8JsonReader(bytes);
        var list = new List<(long, long, long, string, string, string, string)>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth == 1 && reader.ValueTextEquals("archive"))
            {
                reader.Read();
                if (reader.TokenType == JsonTokenType.String && !SameArchive(reader.GetString(), archive))
                    return list; // index of another archive with the same stem
                continue;
            }
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1 || !reader.ValueTextEquals("entries"))
                continue;
            reader.Read(); // StartArray
            while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                var o = doc.RootElement;
                string S(string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                long L(string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
                list.Add((L("off"), L("csize"), L("usize"), S("kind"), S("ext"), S("name"), S("rtype")));
            }
        }
        return list;
    }
}
