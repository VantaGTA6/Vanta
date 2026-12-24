using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Index;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>The face pictures of a head (texture store hashes); <paramref name="Normal"/> is 0 when it has none.</summary>
public readonly record struct FaceSkin(ulong Albedo, ulong Normal);

/// <summary>
/// Face pictures for ped heads. A head drawable binds none: the item presets of packs.rpf list the heads they are for
/// and the face they put on them. A head no preset lists (crowd heads) gets the face of a listed head of the same sex, body
/// and ethnicity code. Built once from the packs.rpf index and kept beside it as <c>head_faces.json</c>.
/// </summary>
public sealed class HeadSkins
{
    public const string FileName = "head_faces.json";

    /// <summary>joaat(head drawable) -> its faces.</summary>
    public SortedDictionary<uint, List<FaceSkin>> ByHead = new();
    /// <summary>The faces of the listed heads by head code (<c>fr1_lat</c>), with the age letter.</summary>
    public SortedDictionary<string, List<(char Age, FaceSkin Skin)>> Library = new(StringComparer.Ordinal);

    /// <summary>Sex, body type and ethnicity, and age letter: <c>cs_ali_head_mr1_afr_000_y_full</c> -> (<c>mr1_afr</c>, y). Null when not a head name.</summary>
    public static (string Code, char Age)? CodeOf(string name)
    {
        var t = name.ToLowerInvariant().Split('_');
        int i = Array.IndexOf(t, "head");
        if (i < 0) return null;
        var rest = t[(i + 1)..];
        if (rest.Length > 0 && rest[0] == "base") rest = rest[1..];
        if (rest.Length == 0 || !PedLook.IsFit(rest[0])) return null;
        bool eth = rest.Length > 1 && rest[1].Length == 3 && rest[1].All(char.IsAsciiLetterLower);
        var age = rest.Skip(2).FirstOrDefault(s => s.Length == 1);
        return (eth ? $"{rest[0]}_{rest[1]}" : rest[0], age is null ? 'm' : age[0]);
    }

    public void Add(IReadOnlyDictionary<uint, string> names, uint head, FaceSkin skin)
    {
        if (!ByHead.TryGetValue(head, out var l)) ByHead[head] = l = new();
        if (!l.Contains(skin)) l.Add(skin);
        if (!names.TryGetValue(head, out var n) || PedLook.SlotOfDrawable(n.ToLowerInvariant()) != "head" || CodeOf(n) is not { } c) return;
        if (!Library.TryGetValue(c.Code, out var v)) Library[c.Code] = v = new();
        if (!v.Contains((c.Age, skin))) v.Add((c.Age, skin));
    }

    /// <summary>The face of a head among those <paramref name="exists"/> accepts; <c>Own</c> is false when another head's stands in.</summary>
    public (FaceSkin Skin, bool Own)? Choose(string head, Func<ulong, bool> exists)
    {
        foreach (var s in ByHead.GetValueOrDefault(NameHash.Joaat(head.ToLowerInvariant())) ?? new())
            if (exists(s.Albedo)) return (s, true);
        if (CodeOf(head) is not { } c) return null;
        foreach (var fits in new Func<string, char, bool>[] { (k, a) => k == c.Code && a == c.Age, (k, _) => k == c.Code, (k, _) => k[0] == c.Code[0] })
        {
            var found = Library.SelectMany(l => l.Value.Where(x => fits(l.Key, x.Age)).Select(x => x.Skin)).Where(s => exists(s.Albedo))
                .OrderBy(s => s.Albedo).Take(1).ToList();
            if (found.Count > 0) return (found[0], false);
        }
        return null;
    }

    /// <summary>The table beside <paramref name="packsJson"/>, built first when it is missing or older than that index.</summary>
    public static HeadSkins Open(string gameDir, string packsJson)
    {
        string folder = Path.GetDirectoryName(packsJson)!, path = Path.Combine(folder, FileName);
        if (File.Exists(path) && File.GetLastWriteTimeUtc(path) >= File.GetLastWriteTimeUtc(packsJson))
            try { return Load(path); } catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { }
        var ctx = new IndexContext { GameDir = gameDir, Folder = folder };
        var t = PedTables.BuildHeadSkins(ctx, ArchiveIndex.Load(packsJson));
        if (t.ByHead.Count > 0) try { t.Save(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return t;
    }

    public void Save(string path) => PedTables.WriteAtomic(path, fs =>
    {
        using var w = new Utf8JsonWriter(fs);
        w.WriteStartObject();
        w.WriteStartObject("by_head");
        foreach (var (k, l) in ByHead)
        {
            w.WriteStartArray(k.ToString());
            foreach (var s in l) { w.WriteNumberValue(s.Albedo); w.WriteNumberValue(s.Normal); }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartObject("library");
        foreach (var (k, l) in Library)
        {
            w.WriteStartArray(k);
            foreach (var (age, s) in l) { w.WriteStringValue(age.ToString()); w.WriteNumberValue(s.Albedo); w.WriteNumberValue(s.Normal); }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
    });

    public static HeadSkins Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var t = new HeadSkins();
        foreach (var kv in doc.RootElement.GetProperty("by_head").EnumerateObject())
            t.ByHead[uint.Parse(kv.Name)] = kv.Value.EnumerateArray().Chunk(2).Select(x => new FaceSkin(x[0].GetUInt64(), x[1].GetUInt64())).ToList();
        foreach (var kv in doc.RootElement.GetProperty("library").EnumerateObject())
            t.Library[kv.Name] = kv.Value.EnumerateArray().Chunk(3).Select(x => (x[0].GetString()![0], new FaceSkin(x[1].GetUInt64(), x[2].GetUInt64()))).ToList();
        return t;
    }
}
