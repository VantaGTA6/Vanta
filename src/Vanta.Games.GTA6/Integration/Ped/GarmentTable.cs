#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6.Integration.Ped;

/// <summary>
/// Every garment, head and body part the listed outfits wear, with each way the game dresses it (colours, pictures, tint,
/// hide masks). A drawable alone does not say its colours: the wardrobe item does, so this is what gives a part put on
/// another character the look it has in the game. Built once from the outfits and kept beside the index.
/// </summary>
public sealed class GarmentTable
{
    public const string FileName = "garment_variants.json";

    /// <summary>One way of wearing a drawable: the outfit part, how many outfits use it, on which models and with which head codes.</summary>
    public sealed class Variant
    {
        public LookPart Part = new();
        public int Outfits;
        public SortedSet<string> Models = new(StringComparer.Ordinal), HeadCodes = new(StringComparer.Ordinal);
    }

    /// <summary>Lower-case drawable name -> its variants, the most worn first.</summary>
    public Dictionary<string, List<Variant>> ByDrawable = new(StringComparer.Ordinal);

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    static string Key(LookPart p) => JsonSerializer.Serialize(new
    {
        p.Tint, p.Colour, p.ColourTag, p.PresetColours, Skins = p.Skins.Select(s => s.Albedo + s.Normal), Remap = p.TexRemap.Select(r => r.Old + r.New),
    }, Json);

    public static GarmentTable Build(IReadOnlyList<string> models, Func<string, Look> load)
    {
        var looks = new Look?[models.Count];
        Look? Try(string m)
        {
            try { return load(m); }
            catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or InvalidDataException) { return null; }
        }
        // the first one reads the shared tables; the others then only read their own resource
        if (models.Count > 0) looks[0] = Try(models[0]);
        Parallel.For(1, models.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 6) }, i => looks[i] = Try(models[i]));

        var t = new GarmentTable();
        var at = new Dictionary<(string, string), Variant>();
        foreach (var look in looks)
            foreach (var o in look?.Outfits ?? new())
            {
                var code = o.Parts.FirstOrDefault(p => p.Slot == "head") is { } head ? HeadSkins.CodeOf(head.Drawable)?.Code : null;
                foreach (var p in o.Parts)
                {
                    if (p.Drawable.Length == 0) continue;
                    var k = (p.Drawable.ToLowerInvariant(), Key(p));
                    if (!at.TryGetValue(k, out var v))
                    {
                        at[k] = v = new Variant { Part = p };
                        if (!t.ByDrawable.TryGetValue(k.Item1, out var l)) t.ByDrawable[k.Item1] = l = new();
                        l.Add(v);
                    }
                    v.Outfits++;
                    v.Models.Add(look!.Model);
                    if (code != null) v.HeadCodes.Add(code);
                }
            }
        foreach (var k in t.ByDrawable.Keys.ToList()) t.ByDrawable[k] = t.ByDrawable[k].OrderByDescending(v => v.Outfits).ToList(); // ties keep the outfit order
        return t;
    }

    /// <summary>Changes when the parts are read differently, so that an older file is built again.</summary>
    const int Version = 2;
    sealed class Stored { public int Version; public Dictionary<string, List<Variant>>? ByDrawable; }

    public void Save(string path) => PedTables.WriteAtomic(path, fs => JsonSerializer.Serialize(fs, new Stored { Version = Version, ByDrawable = ByDrawable }, Json));

    public static GarmentTable Load(string path)
    {
        using var fs = File.OpenRead(path);
        var s = JsonSerializer.Deserialize<Stored>(fs, Json);
        if (s?.Version != Version || s.ByDrawable is null) throw new JsonException("another version of the table");
        return new GarmentTable { ByDrawable = new(s.ByDrawable, StringComparer.Ordinal) };
    }

    /// <summary>The table beside <paramref name="packsJson"/>, built first when it is missing, unreadable or older than that index.</summary>
    public static GarmentTable Open(string packsJson, Func<IReadOnlyList<string>> models, Func<string, Look> load)
    {
        var path = Path.Combine(Path.GetDirectoryName(packsJson)!, FileName);
        if (File.Exists(path) && File.GetLastWriteTimeUtc(path) >= File.GetLastWriteTimeUtc(packsJson))
        {
            try { return Load(path); } catch (Exception ex) when (ex is JsonException or IOException) { }
        }
        var t = Build(models(), load);
        if (t.ByDrawable.Count > 0)
            try { t.Save(path); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return t;
    }

    public IReadOnlyList<Variant> Of(string drawable) =>
        ByDrawable.TryGetValue(drawable.ToLowerInvariant(), out var l) ? l : Array.Empty<Variant>();
}
