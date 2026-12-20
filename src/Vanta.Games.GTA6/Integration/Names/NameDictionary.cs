using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Names;

/// <summary>Lookup context: decides which name source wins when several name the same hash.</summary>
public enum NameContext { Shader, Param, Field, Audio }

/// <summary>
/// Dictionary joaat32 hash -> name, loaded from names.json ({"names":{hex8:[[name,source],..]},"exact":{...}}),
/// as <see cref="NamesStep"/> writes it into the index folder. "exact" is keyed by the joaat of the spelling as
/// written (meta field names with capitals).
/// </summary>
public sealed class NameDictionary
{
    static readonly string[] OrderDefault = { "common", "shaders", "derived", "audio", "mounts", "banks", LocalSource };
    static readonly string[] OrderParam = { "derived", "shaders", "common", "audio", "mounts", "banks", LocalSource };
    static readonly string[] OrderAudio = { "banks", "audio", "mounts", "common", "shaders", "derived", LocalSource };

    readonly Dictionary<uint, List<(string Name, string Source)>> _names = new();
    readonly Dictionary<uint, List<(string Name, string Source)>> _exact = new();

    /// <summary>Source tag of names merged from <see cref="LocalNameCache"/> (learned from the user's own files); ranked last.</summary>
    public const string LocalSource = "local";

    public int NameCount => _names.Count;
    public int ExactCount => _exact.Count;

    public static NameDictionary Load(string path)
    {
        using var doc = JsonDocument.Parse(ReadUtf8(path));
        var d = new NameDictionary();
        Fill(doc.RootElement, "names", d._names);
        Fill(doc.RootElement, "exact", d._exact);
        return d;
    }

    /// <summary>UTF-8; aceita UTF-16 LE com BOM (dumps gerados no Windows).</summary>
    static byte[] ReadUtf8(string path)
    {
        var b = File.ReadAllBytes(path);
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE)
            return System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.Unicode.GetString(b, 2, b.Length - 2));
        return b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? b[3..] : b;
    }

    static void Fill(JsonElement root, string key, Dictionary<uint, List<(string, string)>> into)
    {
        if (!root.TryGetProperty(key, out var obj)) return;
        foreach (var p in obj.EnumerateObject())
        {
            if (!uint.TryParse(p.Name, System.Globalization.NumberStyles.HexNumber, null, out uint h)) continue;
            var list = new List<(string, string)>();
            foreach (var pair in p.Value.EnumerateArray())
            {
                list.Add((pair[0].GetString(), pair[1].GetString()));
            }
            into[h] = list;
        }
    }

    /// <summary>Empty dictionary, filled by <see cref="Merge"/> when there is no names.json.</summary>
    public static NameDictionary Empty() => new NameDictionary();

    /// <summary>
    /// Adds the names of the local cache with source "local", after the names.json sources: names.json wins when both name a hash.
    /// A name goes under its lower-case joaat and, when it differs, under its exact joaat. Returns how many hashes gained a name.
    /// </summary>
    public int Merge(LocalNameCache cache)
    {
        int added = 0;
        foreach (var (hash, name, _) in cache.Entries())
        {
            if (NameHash.Joaat(name) == hash) added += Add(_names, hash, name);
            else if (NameHash.JoaatExact(name) == hash) added += Add(_exact, hash, name);
        }
        return added;
    }

    static int Add(Dictionary<uint, List<(string Name, string Source)>> into, uint hash, string name)
    {
        if (!into.TryGetValue(hash, out var list)) into[hash] = list = new List<(string, string)>();
        foreach (var (n, s) in list) if (s == LocalSource || string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return 0;
        list.Add((name, LocalSource));
        return list.Count == 1 ? 1 : 0;
    }

    /// <summary>Melhor nome para o hash no contexto, ou null. Em Field tenta antes o joaat exato.</summary>
    public string Lookup(uint hash, NameContext ctx = NameContext.Shader)
    {
        string[] order = ctx switch { NameContext.Param => OrderParam, NameContext.Audio => OrderAudio, _ => OrderDefault };
        if (ctx == NameContext.Field && _exact.TryGetValue(hash, out var ex))
        {
            foreach (var src in order)
            {
                foreach (var (n, s) in ex) if (s == src) return n;
            }
        }
        if (!_names.TryGetValue(hash, out var v) || v.Count == 0) return null;
        foreach (var src in order)
        {
            foreach (var (n, s) in v) if (s == src) return n;
        }
        return v[0].Name;
    }

    /// <summary>Aceita o hash como 8 digitos hex (formato dos dumps).</summary>
    public string Lookup(string hex8, NameContext ctx = NameContext.Shader) =>
        uint.TryParse(hex8?.Trim(), System.Globalization.NumberStyles.HexNumber, null, out uint h) ? Lookup(h, ctx) : null;

    /// <summary>Todos os candidatos (nome, fonte) para o hash joaat de minusculas.</summary>
    public IReadOnlyList<(string Name, string Source)> All(uint hash) =>
        _names.TryGetValue(hash, out var v) ? v : Array.Empty<(string, string)>();
}
