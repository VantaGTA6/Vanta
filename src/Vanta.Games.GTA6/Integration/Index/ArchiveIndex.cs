using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Index;

/// <summary>What the first bytes of a carved entry look like (no names come from the encrypted TOC).</summary>
public enum EntryKind : byte
{
    /// <summary>Resource with a "PRD0" tag at 0x10 (type id in the sub type).</summary>
    Resource,
    /// <summary>Resource without a tag: system pointers (0x5xxxxxxx) in its header.</summary>
    RageObj,
    Xml,
    Rbf,
    Pso,
    Gfx,
    Dds,
    Png,
    Text,
    Bin,
}

/// <summary>One carved entry: one or more back-to-back zlib streams (or stored 64 KiB chunks).</summary>
public sealed class IndexEntry
{
    public long Off;
    public long CSize;
    public long USize;
    /// <summary>Each stream: offset, compressed size, decompressed size (equal sizes = stored chunk).</summary>
    public List<long[]> Streams = new();
    public EntryKind Kind;
    public string Sub = "";
    public string Ext = "";
    /// <summary>Name recovered from the resource itself (resource or dictionary name).</summary>
    public string Name;
    /// <summary>Resource tag from the name suffix (dr, ft, dd, bn ...) or "txd".</summary>
    public string RType;
    /// <summary>Drawable names of a drawable dictionary.</summary>
    public List<string> Members;
}

/// <summary>
/// Carving index of one archive, built by <see cref="ArchiveScanner"/> and stored as JSON in the index folder
/// (<see cref="IndexStore"/>). Field names are those the readers in this project already use
/// (archive, entries[].off/csize/usize/streams/kind/sub/ext/name/rtype/members).
/// </summary>
public sealed class ArchiveIndex
{
    public const int FormatVersion = 1;

    public string Archive = "";
    public string Path = "";
    public long Size;
    public long MTime;
    public List<IndexEntry> Entries = new();
    public bool NamesDone;

    public static string KindName(EntryKind k) => k switch
    {
        EntryKind.Resource => "resource",
        EntryKind.RageObj => "rageobj",
        EntryKind.Xml => "xml",
        EntryKind.Rbf => "rbf",
        EntryKind.Pso => "pso",
        EntryKind.Gfx => "gfx",
        EntryKind.Dds => "dds",
        EntryKind.Png => "png",
        EntryKind.Text => "text",
        _ => "bin",
    };

    public static EntryKind ParseKind(string s) => s switch
    {
        "resource" => EntryKind.Resource,
        "rageobj" => EntryKind.RageObj,
        "xml" => EntryKind.Xml,
        "rbf" => EntryKind.Rbf,
        "pso" => EntryKind.Pso,
        "gfx" => EntryKind.Gfx,
        "dds" => EntryKind.Dds,
        "png" => EntryKind.Png,
        "text" => EntryKind.Text,
        _ => EntryKind.Bin,
    };

    public void Save(string path)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
        using (var w = new Utf8JsonWriter(fs))
        {
            w.WriteStartObject();
            w.WriteNumber("vanta_index", FormatVersion);
            w.WriteString("archive", Archive);
            w.WriteString("path", Path);
            w.WriteNumber("size", Size);
            w.WriteNumber("mtime", MTime);
            w.WriteString("container", "rpf9");
            w.WriteBoolean("names_done", NamesDone);
            w.WriteStartArray("entries");
            foreach (var e in Entries)
            {
                w.WriteStartObject();
                w.WriteString("id", Archive + "@" + e.Off.ToString("x"));
                w.WriteNumber("off", e.Off);
                w.WriteNumber("csize", e.CSize);
                w.WriteNumber("usize", e.USize);
                w.WriteStartArray("streams");
                foreach (var s in e.Streams)
                {
                    w.WriteStartArray();
                    w.WriteNumberValue(s[0]);
                    w.WriteNumberValue(s[1]);
                    w.WriteNumberValue(s[2]);
                    w.WriteEndArray();
                }
                w.WriteEndArray();
                w.WriteString("kind", KindName(e.Kind));
                w.WriteString("sub", e.Sub ?? "");
                w.WriteString("ext", e.Ext ?? "");
                if (e.Name != null) w.WriteString("name", e.Name);
                if (e.RType != null) w.WriteString("rtype", e.RType);
                if (e.Members is { Count: > 0 })
                {
                    w.WriteStartArray("members");
                    foreach (var m in e.Members) w.WriteStringValue(m);
                    w.WriteEndArray();
                }
                w.WriteEndObject();
                if (w.BytesPending > 1 << 20) w.Flush();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Reads an index written by <see cref="Save"/> (or an imported one with the same field names).</summary>
    public static ArchiveIndex Load(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var reader = new Utf8JsonReader(bytes);
        var ix = new ArchiveIndex();
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName || reader.CurrentDepth != 1) continue;
            string prop = reader.GetString();
            reader.Read();
            switch (prop)
            {
                case "archive": ix.Archive = reader.GetString() ?? ""; break;
                case "path": ix.Path = reader.GetString() ?? ""; break;
                case "size": ix.Size = reader.GetInt64(); break;
                case "mtime": ix.MTime = reader.GetInt64(); break;
                case "names_done": ix.NamesDone = reader.TokenType == JsonTokenType.True; break;
                case "entries":
                    while (reader.Read() && reader.TokenType == JsonTokenType.StartObject)
                    {
                        using var doc = JsonDocument.ParseValue(ref reader);
                        ix.Entries.Add(ReadEntry(doc.RootElement));
                    }
                    break;
                default: reader.Skip(); break;
            }
        }
        return ix;
    }

    static IndexEntry ReadEntry(JsonElement o)
    {
        string S(string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        long L(string k) => o.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
        var e = new IndexEntry
        {
            Off = L("off"),
            CSize = L("csize"),
            USize = L("usize"),
            Kind = ParseKind(S("kind") ?? ""),
            Sub = S("sub") ?? "",
            Ext = S("ext") ?? "",
            Name = S("name"),
            RType = S("rtype"),
        };
        if (o.TryGetProperty("streams", out var st) && st.ValueKind == JsonValueKind.Array)
            foreach (var s in st.EnumerateArray())
                e.Streams.Add(new[] { s[0].GetInt64(), s[1].GetInt64(), s[2].GetInt64() });
        if (o.TryGetProperty("members", out var m) && m.ValueKind == JsonValueKind.Array)
        {
            e.Members = new List<string>();
            foreach (var x in m.EnumerateArray()) e.Members.Add(x.GetString());
        }
        return e;
    }
}
