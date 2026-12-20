using System;
using System.Collections.Generic;
using System.Linq;

namespace Vanta.Games.GTA6.Integration.Ped;

// Body parts and garments hidden under other garments.
// Ported from SixNG (GPL-3.0, read at commit cee1b17a): pedlook.rs `hidden_masks_for_lod_split` / `hidden_masks_for_lod`
// (which masks reach a part), `cull_twins` (the `_cull_00` / `_undertshirt` twin of a covered garment), and the triangle
// cull in outfit.rs `export_outfit_lod_complete_with_baked_skins` (a triangle goes only when its three vertices are hidden;
// region 0 is never hidden). Not ported: `cull_footwear_masks` (needs PartLayer.feet_masks) and `hide_inserts` (CoverGrid).
// See Integration\Ped\NOTICE.md.

/// <summary>The hide masks that reach one part: cross-layer masks (vertex region byte 0) and its own self masks (byte 1).</summary>
public sealed record PedHideMasks(IReadOnlyList<string> Cross, IReadOnlyList<string> Self)
{
    public bool IsEmpty => Cross.Count == 0 && Self.Count == 0;
}

public static class PedHides
{
    /// <summary>Layer id (joaat "self") of a part's own self-cull masks, tested on region byte 1.</summary>
    public const string SelfLayer = "275822c4";
    /// <summary>Under-shirt neckwear layer: its `_undertshirt` twin is drawn when a closed collar hides regions 18 and 19.</summary>
    public const string UnderShirtNeckwearLayer = "189c9bf8";
    static readonly uint[] NeckwearFrontChest = { 18, 19 };

    /// <summary>
    /// The masks over part <paramref name="i"/> of <paramref name="parts"/> (the parts that are worn) at LOD <paramref name="lod"/>:
    /// every other part's hides on this part's layer (LOD 0 masks, plus the sub-LOD overrides at the highest key 1..3 &lt;= lod),
    /// and this part's own <see cref="SelfLayer"/> masks.
    /// </summary>
    public static PedHideMasks MasksFor(IReadOnlyList<LookPart> parts, int i, int lod)
    {
        var cross = new List<string>();
        var layer = parts[i].Layer;
        if (layer is not null && layer != SelfLayer)
        {
            for (int j = 0; j < parts.Count; j++)
                if (j != i) cross.AddRange(parts[j].Hides.Where(h => h.Layer == layer).Select(h => h.Mask));
            if (lod > 0)
            {
                uint target = (uint)Math.Min(lod, 3);
                var keys = parts.Where((_, j) => j != i).SelectMany(q => q.HidesSub).Where(h => h.Layer == layer && h.Sub >= 1 && h.Sub <= target).Select(h => h.Sub).ToList();
                if (keys.Count > 0)
                {
                    uint k = keys.Max();
                    for (int j = 0; j < parts.Count; j++)
                        if (j != i) cross.AddRange(parts[j].HidesSub.Where(h => h.Layer == layer && h.Sub == k).Select(h => h.Mask));
                }
            }
        }
        var self = parts[i].Hides.Where(h => h.Layer == SelfLayer).Select(h => h.Mask).ToList();
        return new PedHideMasks(cross, self);
    }

    /// <summary>
    /// Garments to draw as their covered twin: a `_full` part whose layer another worn part hides becomes its `_cull_00`
    /// (a t-shirt under an open shirt), or `_undertshirt` for under-shirt neckwear when both front-chest regions are hidden.
    /// Returns `_full` drawable name -&gt; twin name.
    /// </summary>
    public static Dictionary<string, string> CullTwins(IReadOnlyList<LookPart> parts, Func<string, bool> exists)
    {
        var o = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (!p.Drawable.EndsWith("_full", StringComparison.Ordinal) || p.Layer is null || p.Layer == SelfLayer) continue;
            var stem = p.Drawable[..^5];
            var masks = parts.Where((_, j) => j != i).SelectMany(q => q.Hides).Where(h => h.Layer == p.Layer && h.Mask.Any(c => c != '0')).Select(h => h.Mask).ToList();
            if (masks.Count == 0) continue;
            var cull = stem + "_cull_00";
            if (exists(cull)) { o[p.Drawable] = cull; continue; }
            if (p.Layer == UnderShirtNeckwearLayer && NeckwearFrontChest.All(r => masks.Any(m => Wardrobe.MaskHas(m, r))))
            {
                var under = stem + "_undertshirt";
                if (exists(under)) o[p.Drawable] = under;
            }
        }
        return o;
    }

    /// <summary>Lookup table: region n (0..255) is hidden by any of <paramref name="masks"/>. Region 0 never is.</summary>
    public static bool[] Table(IReadOnlyList<string> masks)
    {
        var t = new bool[256];
        if (masks.Count == 0) return t;
        for (uint n = 1; n < 256; n++) t[n] = masks.Any(m => Wardrobe.MaskHas(m, n));
        return t;
    }

    /// <summary>
    /// The triangles of a geometry that stay visible: a triangle is dropped only when all three vertices are hidden
    /// (region byte 0 in the cross table, or region byte 1 in the self table). Without a region stream nothing is hidden.
    /// </summary>
    public static ushort[] Cull(ushort[] indices, uint[]? regions, bool[] cross, bool[] self, out int dropped)
    {
        dropped = 0;
        if (regions is null || indices.Length < 3) return indices;
        bool Gone(int v) => v < regions.Length && (cross[regions[v] & 0xFF] || self[(regions[v] >> 8) & 0xFF]);
        var keep = new List<ushort>(indices.Length);
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            if (Gone(indices[t]) && Gone(indices[t + 1]) && Gone(indices[t + 2])) { dropped++; continue; }
            keep.Add(indices[t]); keep.Add(indices[t + 1]); keep.Add(indices[t + 2]);
        }
        return dropped == 0 ? indices : keep.ToArray();
    }
}
