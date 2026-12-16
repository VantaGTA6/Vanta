using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/texusers.rs (TexUsers::load, users). Ver NOTICE.md.
// Le o indice <work>\index\texture_users.jsonl.gz que o SixNG gera (`sixng texture-users`).

/// <summary>Quais materiais usam cada textura e quais modelos usam cada material.</summary>
public sealed class TexUsers
{
    public sealed record TexMaterial(string Shader, List<(string Slot, ulong Hash)> Slots);

    public List<TexMaterial> Materials { get; } = new();
    /// <summary>(id da entrada, nome)</summary>
    public List<(string Id, string Name)> Models { get; } = new();
    public Dictionary<ulong, List<int>> ByTexture { get; } = new();
    public List<List<int>> MaterialModels { get; } = new();

    public static TexUsers Load(string path)
    {
        var t = new TexUsers();
        using var fs = File.OpenRead(path);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var sr = new StreamReader(gz);
        string? line;
        while ((line = sr.ReadLine()) is not null)
        {
            if (line.Length == 0) continue;
            using var d = JsonDocument.Parse(line);
            var root = d.RootElement;
            if (root.TryGetProperty("m", out var m))
            {
                var slots = new List<(string, ulong)>();
                if (m.GetArrayLength() > 1 && m[1].ValueKind == JsonValueKind.Array)
                    foreach (var s in m[1].EnumerateArray())
                        slots.Add((s[0].GetString() ?? "", ulong.TryParse(s[1].GetString(), System.Globalization.NumberStyles.HexNumber, null, out var h) ? h : 0));
                t.Materials.Add(new TexMaterial(m[0].GetString() ?? "", slots));
            }
            else if (root.TryGetProperty("mats", out var ms) && ms.ValueKind == JsonValueKind.Array)
            {
                int mi = t.Models.Count;
                t.Models.Add((root.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "", root.TryGetProperty("name", out var nm) ? nm.GetString() ?? "" : ""));
                foreach (var k in ms.EnumerateArray())
                    if (k.TryGetInt32(out var ki) && ki >= 0 && ki < t.MaterialModels.Count) t.MaterialModels[ki].Add(mi);
            }
            while (t.MaterialModels.Count < t.Materials.Count) t.MaterialModels.Add(new List<int>());
        }
        for (int i = 0; i < t.Materials.Count; i++)
            foreach (var h in t.Materials[i].Slots.Select(s => s.Hash).Distinct().OrderBy(x => x))
            {
                if (!t.ByTexture.TryGetValue(h, out var l)) t.ByTexture[h] = l = new List<int>();
                l.Add(i);
            }
        return t;
    }

    /// <summary>Materiais que usam <paramref name="hash"/>, os mais usados primeiro (ordem estavel).</summary>
    public List<int> Users(ulong hash) =>
        ByTexture.TryGetValue(hash, out var v) ? v.OrderByDescending(m => MaterialModels[m].Count).ToList() : new List<int>();
}
