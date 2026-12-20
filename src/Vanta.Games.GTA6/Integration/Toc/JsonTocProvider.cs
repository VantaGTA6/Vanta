using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6.Integration.Toc;

/// <summary>
/// Le toc_&lt;archive&gt;.json (saida de `sixng toc --files`) e expoe as entradas do TOC.
/// Como IRpf9TocProvider so lista: por padrao TryReadToc devolve false e o carving atual de Rpf9File continua
/// montando a arvore e lendo os dados. Com <see cref="PopulateTree"/> = true, as entradas da tabela raiz entram em
/// root.Files (sem dados extraiveis alem do que Rpf9File ja le por offset) e o carving e pulado.
/// </summary>
public sealed class JsonTocProvider : IRpf9TocProvider
{
    readonly string _dumpsDir;
    readonly ConcurrentDictionary<string, TocArchive> _cache = new(StringComparer.OrdinalIgnoreCase);

    public JsonTocProvider(string dumpsDir) => _dumpsDir = dumpsDir;

    public bool PopulateTree { get; set; }

    /// <summary>Entradas do TOC do archive (ex.: "common.rpf"), ou null se nao ha dump dele.</summary>
    public TocArchive Get(string archiveFileName)
    {
        string stem = Path.GetFileNameWithoutExtension(archiveFileName);
        if (_cache.TryGetValue(stem, out var hit)) return hit;
        var path = Path.Combine(_dumpsDir, "toc_" + stem + ".json");
        if (!File.Exists(path)) return null;
        return _cache.GetOrAdd(stem, _ => LoadCached(path));
    }

    public bool TryReadToc(Rpf9File archive, BinaryReader br, Rpf9DirectoryEntry root)
    {
        var toc = Get(archive.Name);
        if (toc?.Root == null || !PopulateTree) return false;
        // anim.rpf: os dicionarios de clipes ganham o nome do proprio recurso (+0x38) e a extensao .ycd9 (offset do recurso = offset da entrada + 0x10)
        // Os dicionarios ficam em tabelas aninhadas (a raiz de anim.rpf tem so ~265 entradas): os que nao sao entrada da raiz entram como arquivos da raiz.
        var dicts = archive.Name.Equals("anim.rpf", StringComparison.OrdinalIgnoreCase) ? Anim.ClipDictionaryLoader.List(archive.FilePath, toc) : null;
        var dictNames = dicts?.ToDictionary(d => d.Offset, d => d.Name + ".ycd9");
        var rootOffsets = new HashSet<long>(toc.Root.Entries.Select(e => (long)e.Offset + 0x10));
        foreach (var e in toc.Root.Entries)
        {
            string name = dictNames != null && dictNames.TryGetValue((long)e.Offset + 0x10, out var dn) ? dn : $"toc_{e.Row:D5}_0x{e.Offset:X}";
            var fe = new Rpf9FileEntry
            {
                Archive = archive,
                Parent = root,
                Name = name,
                Path = archive.Path + "\\" + name,
                Offset = e.Offset,
                Size = (long)e.StoredSize,
                UncompressedSize = (uint)Math.Min(e.UnpackedSize, uint.MaxValue),
                Flags = e.Flags,
                FileId64 = e.Id ?? 0,
                IsEncrypted = e.IsProtected,
                IsResource = e.ResourceType.HasValue,
            };
            root.Files.Add(fe);
            archive.AllEntries.Add(fe);
        }
        foreach (var d in dicts ?? new())
        {
            if (rootOffsets.Contains(d.Offset)) continue;
            var fe = new Rpf9FileEntry
            {
                Archive = archive,
                Parent = root,
                Name = d.Name + ".ycd9",
                Path = archive.Path + "\\" + d.Name + ".ycd9",
                Offset = (ulong)(d.Offset - 0x10),
                IsResource = true,
            };
            root.Files.Add(fe);
            archive.AllEntries.Add(fe);
        }
        return true;
    }

    /// <summary>Le o arquivo como UTF-8. Os dumps do SixNG gerados no Windows podem vir em UTF-16 LE com BOM.</summary>
    public static byte[] ReadUtf8(string path)
    {
        var b = File.ReadAllBytes(path);
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
            return System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.Unicode.GetString(b, 2, b.Length - 2));
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return b[3..];
        return b;
    }
    /// <summary>Como <see cref="Load"/>, mas usa a copia binaria de <see cref="TocCache"/> quando o JSON nao mudou.</summary>
    public static TocArchive LoadCached(string path)
    {
        long start = Vanta.Core.Engine.VantaBench.Stamp();
        try { return TocCache.Load(path, Load); }
        finally { Vanta.Core.Engine.VantaBench.AddTime("toc.load", start); }
    }

    /// <summary>Le o JSON por tabela (o de levels tem 260 MB; o DOM de uma tabela por vez cabe em memoria).</summary>
    public static TocArchive Load(string path)
    {
        var bytes = ReadUtf8(path);
        var reader = new Utf8JsonReader(bytes);
        string archive = null;
        var tables = new List<TocTable>();
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1) continue;
            if (reader.ValueTextEquals("archive"))
            {
                reader.Read();
                archive = reader.GetString();
            }
            else if (reader.ValueTextEquals("tables"))
            {
                reader.Read(); // StartArray
                while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
                {
                    using var doc = JsonDocument.ParseValue(ref reader);
                    tables.Add(ReadTable(doc.RootElement));
                }
            }
        }
        LinkNested(tables);
        return new TocArchive { Archive = archive, Tables = tables };
    }

    static TocTable ReadTable(JsonElement t)
    {
        ulong tbase = t.GetProperty("base").GetUInt64();
        var list = new List<TocEntry>();
        if (t.TryGetProperty("entries", out var entries))
        {
            foreach (var e in entries.EnumerateArray())
            {
                list.Add(new TocEntry
                {
                    Row = e.GetProperty("row").GetInt32(),
                    Offset = e.GetProperty("offset").GetUInt64(),
                    StoredSize = e.GetProperty("stored").GetUInt64(),
                    UnpackedSize = e.GetProperty("unpacked").GetUInt64(),
                    Flags = e.GetProperty("flags").GetUInt32(),
                    KeyId = Hex32(e, "key_id"),
                    ResourceType = e.TryGetProperty("resource_type", out var rt) && rt.ValueKind == JsonValueKind.Number ? rt.GetUInt32() : null,
                    Id = Hex64(e, "id"),
                });
            }
        }
        return new TocTable
        {
            Base = tbase,
            Rows = t.GetProperty("rows").GetInt32(),
            DeclaredFiles = t.GetProperty("files").GetInt32(),
            DeclaredProtected = t.GetProperty("protected").GetInt32(),
            DeclaredResources = t.GetProperty("resources").GetInt32(),
            Entries = list,
        };
    }

    static uint? Hex32(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
            ? uint.Parse(v.GetString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture) : null;

    static ulong? Hex64(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String
            ? ulong.Parse(v.GetString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture) : null;

    /// <summary>Uma entrada e archive aninhado se (Base da tabela + offset) e a Base de outra tabela.</summary>
    internal static void LinkNested(List<TocTable> tables)
    {
        var bases = new HashSet<ulong>();
        foreach (var t in tables) if (t.Base != 0) bases.Add(t.Base);
        if (bases.Count == 0) return;
        foreach (var t in tables)
        {
            foreach (var e in t.Entries)
            {
                ulong abs = t.Base + e.Offset;
                if (bases.Contains(abs)) e.NestedBase = abs;
            }
        }
    }
}
