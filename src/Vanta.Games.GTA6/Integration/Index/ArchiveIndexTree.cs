using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>
/// Explorer tree from an archive index (<c>&lt;stem&gt;.json</c>, see <see cref="IndexStore"/>): every carved entry
/// with the name recovered from it, grouped in folders by resource type (dr, ft, dd, txd ...). Replaces the quick
/// built-in carving, which only scans the first 64 MB of an archive and stops at 256 entries. The entry offset is the
/// resource offset that <see cref="Rpf9File.LoadResourceSegments"/> takes, so models open and export as before.
/// Vanta's own index folder is searched first, then any imported index folder. No index for an archive: falls back to
/// <paramref name="fallback"/> and then to the built-in carving.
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

        var folders = new Dictionary<string, Rpf9DirectoryEntry>(StringComparer.Ordinal);
        foreach (var e in entries)
        {
            string folder = FolderFor(e.RType, e.Kind);
            if (!folders.TryGetValue(folder, out var dir))
            {
                dir = new Rpf9DirectoryEntry { Archive = archive, Parent = root, Name = folder, Path = root.Path + "\\" + folder };
                folders[folder] = dir;
                root.Directories.Add(dir);
                archive.AllEntries.Add(dir);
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
        return true;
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
