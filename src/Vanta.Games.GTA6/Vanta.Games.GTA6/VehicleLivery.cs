#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.Integration.Vehicles;

namespace Vanta.Games.GTA6;

/// <summary>One sticker as it lands on the vehicle: picture, colours, zones, UV set and the transform into its picture.</summary>
public sealed record LiverySticker(string Name, ulong Texture, bool Mask, uint[] Colours, int Layer, int[] Zones, int UvSet, float[] Uv);

/// <summary>A livery of the vehicle: the configuration's own stickers or a brand (a variation with sticker parts).</summary>
public sealed record VehicleLiveryInfo(string Name, List<LiverySticker> Stickers);

/// <summary>
/// Vehicle stickers and liveries. In the game a sticker is a layer of the vehicle paint shader, drawn where the sticker's
/// transform of a mesh UV set lies inside [0,1] on faces whose zone id (second vertex colour, byte 3) the layout names.
/// Here each sticker becomes a cut-out mesh: the matching faces clipped to the sticker's square, lifted a little off the
/// surface, textured with the sticker picture (mask pictures coloured with the sticker's three colours).
/// </summary>
public static class VehicleLivery
{
    public const float Lift = 0.0008f, LiftStep = 0.0002f;
    public const int MaxStickers = 64;
    /// <summary>Zones that mean "the rest of the model" (63) or appear on nearly every model (0, 255).</summary>
    static bool Generic(int z) => z is 0 or 63 or 255;

    /// <summary>The game's sticker transform: picture uv = (U a + V b + ou, U c + V d + ov) of the mesh UV (U, V).</summary>
    public static float[] GameUv(float posX, float posY, float sizeX, float sizeY, float degrees)
    {
        float a = degrees * MathF.PI / 180f, s = MathF.Sin(a), c = MathF.Cos(a);
        float px = posX - 0.5f, py = posY - 0.5f;
        return new[] { sizeX * c, -sizeX * s, sizeY * s, sizeY * c, sizeX * (c * px - s * py) + 0.5f, sizeY * (s * px + c * py) + 0.5f };
    }

    /// <summary>The stickers of sticker entries (modifier records), sorted by layer; entries without a picture or layout are left out.</summary>
    public static List<LiverySticker> Resolve(VehicleMetaTables t, IEnumerable<uint> entries)
    {
        var layouts = t.StickerLayouts.GroupBy(l => (l.Group, l.Name)).ToDictionary(g => g.Key, g => g.First());
        var outp = new List<LiverySticker>();
        var seen = new HashSet<(uint, uint, uint)>();
        foreach (var en in entries)
        {
            if (!t.StickerEntries.TryGetValue(en, out var e) || e.Sticker == 0) continue;
            if (!seen.Add((e.Sticker, e.Group, e.Layout))) continue;
            if (!t.Stickers.TryGetValue(e.Sticker, out var s) || s.Texture == 0) continue;
            if (!layouts.TryGetValue((e.Group, e.Layout), out var l) || l.Zones.Length == 0) continue;
            int set = Math.Clamp(l.UvSet, 1, 4) - 1;
            outp.Add(new LiverySticker(Meta7a.LookupName(e.Sticker) ?? e.Sticker.ToString("x8"), s.Texture, s.Mask, s.Colours,
                Math.Min(s.Layer, 3), l.Zones, set, GameUv(l.X, l.Y, l.ScaleX, l.ScaleY, l.Rotation)));
        }
        return outp.OrderBy(x => x.Layer).ToList();
    }

    /// <summary>
    /// The vehicle's liveries: its configuration's own stickers (first, when it has any), then every brand: a variation of
    /// the vehicle whose slots (its parents' first, the child's replacing them) fit parts with sticker entries. A slot with
    /// several options fits its first.
    /// </summary>
    public static List<VehicleLiveryInfo> Liveries(VehicleSetup setup, VehicleFit? fit)
    {
        var t = setup.Tables;
        var outp = new List<VehicleLiveryInfo>();
        if (fit != null && fit.StickerEntries.Count > 0 && Resolve(t, fit.StickerEntries) is { Count: > 0 } own)
            outp.Add(new VehicleLiveryInfo("configuration stickers", own));
        var byName = new Dictionary<uint, VehVariation>();
        foreach (var v in t.Variations) byName.TryAdd(v.Name, v);
        var done = new HashSet<uint>();
        foreach (var v in setup.Variations.OrderBy(v => Meta7a.LookupName(v.Name) ?? v.Name.ToString("x8"), StringComparer.Ordinal))
        {
            if (!done.Add(v.Name)) continue;
            var chain = new List<VehVariation>();
            var stack = new Stack<VehVariation>();
            stack.Push(v);
            var visited = new HashSet<uint>();
            while (stack.Count > 0 && chain.Count < 16)
            {
                var x = stack.Pop();
                if (!visited.Add(x.Name)) continue;
                chain.Add(x);
                foreach (var p in x.Parents) if (byName.TryGetValue(p, out var pv)) stack.Push(pv);
            }
            var slots = new Dictionary<uint, VehOption[]>();
            foreach (var x in Enumerable.Reverse(chain)) foreach (var s in x.Slots) slots[s.Slot] = s.Options;
            var entries = new List<uint>();
            foreach (var opts in slots.Values)
            {
                if (opts.Length == 0 || setup.ModOf(opts[0].Part) is not { } m) continue;
                entries.AddRange(m.Modifiers.Where(t.StickerEntries.ContainsKey));
            }
            if (entries.Count == 0) continue;
            var st = Resolve(t, entries);
            if (st.Count > 0) outp.Add(new VehicleLiveryInfo(Meta7a.LookupName(v.Name) ?? $"variation {v.Name:x8}", st));
        }
        return outp;
    }

    static int ZoneOf(Gta6DecodedGeometry g, int v) => g.Colors1 is { } c && v < c.Length ? (int)(c[v] >> 24) : -1;

    static Vector2[]? UvSet(Gta6DecodedGeometry g, int set) => set switch { 0 => g.Uv0, 1 => g.Uv1, 2 => g.Uv2, 3 => g.Uv3, _ => null };

    /// <summary>The model a geometry of an assembly came from ("<c>name/geomNN</c>", "<c>name@bone/geomNN</c>").</summary>
    public static string ModelOf(Gta6DecodedGeometry g)
    {
        var n = g.Name ?? "";
        int cut = n.IndexOfAny(new[] { '/', '@' });
        return cut > 0 ? n[..cut] : n;
    }

    /// <summary>
    /// Decal meshes of the stickers on an assembly: for sticker n (sorted by layer), the faces of
    /// <paramref name="paintable"/> geometries whose zone it names, clipped to the sticker's square and lifted
    /// <see cref="Lift"/> + n x <see cref="LiftStep"/> along the normal. <paramref name="shaderOf"/> gives sticker n its
    /// material. A sticker naming non-generic zones lands on every model that has one of them; one with only generic
    /// zones on the body (<paramref name="bodyModel"/>).
    /// </summary>
    public static List<Gta6DecodedGeometry> Decals(Gta6DecodedDrawable d, IReadOnlyList<LiverySticker> stickers, string bodyModel,
        Func<Gta6DecodedGeometry, bool> paintable, Func<int, int> shaderOf, List<string>? notes = null)
    {
        var outp = new List<Gta6DecodedGeometry>();
        var geoms = d.Geometries.Where(g => g.Colors1 != null && paintable(g)).ToList();
        for (int n = 0; n < Math.Min(stickers.Count, MaxStickers); n++)
        {
            var s = stickers[n];
            var on = new bool[256];
            foreach (var z in s.Zones) if (z is >= 0 and < 256) on[z] = true;
            bool specific = s.Zones.Any(z => !Generic(z));
            HashSet<string>? models = null;
            if (specific)
            {
                models = new HashSet<string>();
                foreach (var g in geoms)
                    for (int v = 0; v < g.Positions.Length; v++)
                        if (ZoneOf(g, v) is int z and >= 0 && !Generic(z) && on[z]) { models.Add(ModelOf(g)); break; }
                if (models.Count == 0) models = null;
            }
            float lift = Lift + LiftStep * n;
            int tris = 0;
            foreach (var g in geoms)
            {
                string model = ModelOf(g);
                if (models != null ? !models.Contains(model) : model != bodyModel) continue;
                var uvs = UvSet(g, s.UvSet);
                if (uvs == null || uvs.Length != g.Positions.Length) continue;
                var dec = Cut(g, uvs, s, on, lift, $"livery/{n:00} {s.Name}@{model}", shaderOf(n));
                if (dec != null) { outp.Add(dec); tris += dec.Indices.Length / 3; }
            }
            if (tris == 0) notes?.Add($"sticker {s.Name}: covers nothing on this model");
        }
        return outp;
    }

    static Gta6DecodedGeometry? Cut(Gta6DecodedGeometry g, Vector2[] uvs, LiverySticker s, bool[] on, float lift, string name, int shader)
    {
        var m = s.Uv;
        Vector2 At(int v) { var p = uvs[v]; return new Vector2(p.X * m[0] + p.Y * m[1] + m[4], p.X * m[2] + p.Y * m[3] + m[5]); }
        var pos = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<ushort>();
        var j0 = new List<ushort>(); var w0 = new List<byte>();
        bool skinned = g.HasSkinning && g.Joints0 != null && g.Weights0 != null;
        for (int t = 0; t + 2 < g.Indices.Length; t += 3)
        {
            int a = g.Indices[t], b = g.Indices[t + 1], c = g.Indices[t + 2];
            int z = ZoneOf(g, a);
            if (z < 0 || !on[z]) continue;
            Vector2 ta = At(a), tb = At(b), tc = At(c);
            if (!float.IsFinite(ta.X + ta.Y + tb.X + tb.Y + tc.X + tc.Y)) continue;
            if (ta.X < 0 && tb.X < 0 && tc.X < 0 || ta.X > 1 && tb.X > 1 && tc.X > 1
                || ta.Y < 0 && tb.Y < 0 && tc.Y < 0 || ta.Y > 1 && tb.Y > 1 && tc.Y > 1) continue;
            // clip in picture space; corners keep barycentric weights
            var poly = new List<(Vector2 P, Vector3 W)> { (ta, Vector3.UnitX), (tb, Vector3.UnitY), (tc, Vector3.UnitZ) };
            poly = Clip(poly, p => p.X); poly = Clip(poly, p => 1 - p.X); poly = Clip(poly, p => p.Y); poly = Clip(poly, p => 1 - p.Y);
            if (poly.Count < 3 || pos.Count + poly.Count > 65000) continue;
            int start = pos.Count;
            foreach (var (p, w) in poly)
            {
                var n3 = g.Normals is { Length: > 0 } gn ? Vector3.Normalize(gn[a] * w.X + gn[b] * w.Y + gn[c] * w.Z) : Vector3.UnitZ;
                if (!float.IsFinite(n3.X)) n3 = Vector3.UnitZ;
                pos.Add(g.Positions[a] * w.X + g.Positions[b] * w.Y + g.Positions[c] * w.Z + n3 * lift);
                nrm.Add(n3);
                uv.Add(p);
                if (skinned)
                {
                    int corner = w.X >= w.Y && w.X >= w.Z ? a : w.Y >= w.Z ? b : c;
                    for (int k = 0; k < 4; k++) { j0.Add(g.Joints0![corner * 4 + k]); w0.Add(g.Weights0![corner * 4 + k]); }
                }
            }
            for (int k = 1; k + 1 < poly.Count; k++) { idx.Add((ushort)start); idx.Add((ushort)(start + k)); idx.Add((ushort)(start + k + 1)); }
        }
        if (idx.Count == 0) return null;
        return new Gta6DecodedGeometry
        {
            Name = name, LodIndex = 0, NativeModelIndex = g.NativeModelIndex, NativeModelMask = g.NativeModelMask, NativeModelGeometryCount = g.NativeModelGeometryCount,
            GeomIndex = g.GeomIndex, ShaderIndex = shader, RenderBucket = 0x04, MinorAxis = g.MinorAxis,
            Positions = pos.ToArray(), Normals = nrm.ToArray(), NormalsFromGame = g.NormalsFromGame, Uv0 = uv.ToArray(), Indices = idx.ToArray(),
            HasSkinning = skinned, Joints0 = skinned ? j0.ToArray() : null, Weights0 = skinned ? w0.ToArray() : null,
            BonePalette = skinned ? g.BonePalette : null, ModelBoneMask = g.ModelBoneMask,
        };
    }

    static List<(Vector2 P, Vector3 W)> Clip(List<(Vector2 P, Vector3 W)> poly, Func<Vector2, float> inside)
    {
        var outp = new List<(Vector2, Vector3)>();
        for (int i = 0; i < poly.Count; i++)
        {
            var cur = poly[i]; var prev = poly[(i + poly.Count - 1) % poly.Count];
            float dc = inside(cur.P), dp = inside(prev.P);
            if (dc >= 0)
            {
                if (dp < 0) { float t = dp / (dp - dc); outp.Add((Vector2.Lerp(prev.P, cur.P, t), Vector3.Lerp(prev.W, cur.W, t))); }
                outp.Add(cur);
            }
            else if (dp >= 0) { float t = dp / (dp - dc); outp.Add((Vector2.Lerp(prev.P, cur.P, t), Vector3.Lerp(prev.W, cur.W, t))); }
        }
        return outp;
    }

    static float Lin(byte v) { float c = v / 255f; return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f); }
    static byte Enc(float l) { l = Math.Clamp(l, 0, 1); float s = l <= 0.0031308f ? 12.92f * l : 1.055f * MathF.Pow(l, 1 / 2.4f) - 0.055f; return (byte)(s * 255 + 0.5f); }

    /// <summary>
    /// The sticker's picture as RGBA (sRGB, straight alpha): a mask picture's red, green and blue are the cover of the
    /// sticker's three colours (stored linear, red in the low byte); another picture keeps its colours, tinted by the
    /// first colour when it has one. <paramref name="rgba"/> is the source picture (RGBA).
    /// </summary>
    public static byte[] Bake(LiverySticker s, byte[] rgba)
    {
        var o = new byte[rgba.Length];
        Vector3 Col(int k) => k < s.Colours.Length && s.Colours[k] != 0
            ? new Vector3((byte)s.Colours[k] / 255f, (byte)(s.Colours[k] >> 8) / 255f, (byte)(s.Colours[k] >> 16) / 255f) : Vector3.One;
        var c0 = Col(0); var c1 = Col(1); var c2 = Col(2);
        for (int i = 0; i + 3 < rgba.Length; i += 4)
        {
            float r = rgba[i] / 255f, g = rgba[i + 1] / 255f, b = rgba[i + 2] / 255f;
            Vector3 lin; float a;
            if (s.Mask)
            {
                float sum = r + g + b;
                lin = (c0 * r + c1 * g + c2 * b) / MathF.Max(sum, 1e-4f);
                a = Math.Clamp(sum, 0, 1);
            }
            else
            {
                lin = new Vector3(Lin(rgba[i]), Lin(rgba[i + 1]), Lin(rgba[i + 2])) * c0;
                a = rgba[i + 3] / 255f;
            }
            o[i] = Enc(lin.X); o[i + 1] = Enc(lin.Y); o[i + 2] = Enc(lin.Z); o[i + 3] = (byte)(a * 255 + 0.5f);
        }
        return o;
    }
}
