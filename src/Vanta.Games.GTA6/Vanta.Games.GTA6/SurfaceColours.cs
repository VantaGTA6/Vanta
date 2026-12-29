#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;
using Vanta.Games.GTA6.Integration.Ped;
using Vanta.Games.GTA6.RPF9;

namespace Vanta.Games.GTA6;

/// <summary>
/// Base colours of the materials that bind no colour texture: clothing (<c>ped_standard*</c>) and weapons. The colour is a
/// layered-material preset (<see cref="MatLib"/>, one colour per sub-material), a tint palette row or the item's own flat
/// colour, times the fabric's shade map. A texel's sub-material comes from the <c>materialid</c> texture (red x 63), else the
/// vertices are numbered (COLOR0 green = 4 x id + 2) and the geometry is split so each piece has one colour.
/// The preset's gradient stops, tiling surface and tint-mask layers are not applied.
/// </summary>
public sealed class SurfaceColours
{
    public const uint DiffuseParam = 0xC8E8C282, PackedParam = 0xC6F46E79, ShadeParam = 0x739E3D0D, MaterialIdParam = 0x8ADB8480;
    /// <summary>The fabric shade (green) of plain cloth.</summary>
    const float PlainShade = 125f;

    readonly Func<ulong, Texture?>? _textures;
    readonly IReadOnlyDictionary<ulong, Rpf9FileEntry>? _byHash;
    readonly Func<uint, Palette?>? _palette;
    readonly Dictionary<ulong, Pixels?> _pixels = new();
    readonly Dictionary<string, Texture?> _baked = new();

    public sealed record Pixels(int W, int H, byte[] Rgba);

    public SurfaceColours(Func<ulong, Texture?>? textures, IReadOnlyDictionary<ulong, Rpf9FileEntry>? byHash, Func<uint, Palette?>? palette = null)
    {
        _textures = textures; _byHash = byHash; _palette = palette;
    }

    /// <summary>Sub-material of a numbered vertex.</summary>
    public static int SubMaterial(uint colour0) => (int)((colour0 >> 8 & 0xFF) >> 2) & 7;

    /// <summary>The colour of a sub-material: its own, else sub-material 0's, else the first one there is.</summary>
    public static byte[]? Pick(IReadOnlyList<byte[]?> subs, int sub) =>
        (sub < subs.Count ? subs[sub] : null) ?? (subs.Count > 0 ? subs[0] : null) ?? subs.FirstOrDefault(c => c != null);

    /// <summary>
    /// <paramref name="g"/> cut into one geometry per colour of its vertex sub-materials (a triangle takes its first vertex's),
    /// with only the vertices each one uses; the geometry itself when it has a single colour or no numbers.
    /// </summary>
    public static List<(int Sub, Gta6DecodedGeometry Geometry)> Split(Gta6DecodedGeometry g, IReadOnlyList<byte[]?> subs)
    {
        if (g.Colors0 is not { } c || c.Length != g.Positions.Length || g.Indices.Length < 3) return new() { (0, g) };
        // sub-materials of the same colour stay together, under the first of them
        var colours = Enumerable.Range(0, 8).Select(i => Pick(subs, i) is { } k ? k[0] << 16 | k[1] << 8 | k[2] : -1).ToArray();
        var bySub = new SortedDictionary<int, List<ushort>>();
        for (int i = 0; i + 2 < g.Indices.Length; i += 3)
        {
            int s = Array.IndexOf(colours, colours[SubMaterial(c[g.Indices[i]])]);
            if (!bySub.TryGetValue(s, out var l)) bySub[s] = l = new();
            l.Add(g.Indices[i]); l.Add(g.Indices[i + 1]); l.Add(g.Indices[i + 2]);
        }
        if (bySub.Count == 1) return new() { (bySub.Keys.First(), g) };
        return bySub.Select(kv => (kv.Key, Subset(g, $"{g.Name}#{kv.Key}", kv.Value))).ToList();
    }

    static Gta6DecodedGeometry Subset(Gta6DecodedGeometry g, string name, List<ushort> indices)
    {
        int n = g.Positions.Length;
        var used = indices.Distinct().OrderBy(x => x).ToArray();
        var to = new ushort[n];
        for (int i = 0; i < used.Length; i++) to[used[i]] = (ushort)i;
        T[]? Take<T>(T[]? a, int per = 1)
        {
            if (a == null || a.Length != n * per) return a;
            var o = new T[used.Length * per];
            for (int i = 0; i < used.Length; i++) Array.Copy(a, used[i] * per, o, i * per, per);
            return o;
        }
        return new Gta6DecodedGeometry
        {
            Name = name, LodIndex = g.LodIndex, NativeModelIndex = g.NativeModelIndex, NativeModelMask = g.NativeModelMask,
            NativeModelGeometryCount = g.NativeModelGeometryCount, GeomIndex = g.GeomIndex, ShaderIndex = g.ShaderIndex,
            RenderBucket = g.RenderBucket, MinorAxis = g.MinorAxis, Positions = Take(g.Positions)!, Normals = Take(g.Normals)!,
            Tangents = Take(g.Tangents)!, NormalsFromGame = g.NormalsFromGame, Uv0 = Take(g.Uv0)!, Uv1 = Take(g.Uv1)!, Uv2 = Take(g.Uv2)!,
            Uv3 = Take(g.Uv3)!, Colors0 = Take(g.Colors0)!, Colors1 = Take(g.Colors1)!, Regions = Take(g.Regions)!,
            Indices = indices.Select(i => to[i]).ToArray(), HasSkinning = g.HasSkinning, BonePalette = g.BonePalette,
            Joints0 = Take(g.Joints0, 4)!, Weights0 = Take(g.Weights0, 4)!, Joints1 = Take(g.Joints1, 4)!, Weights1 = Take(g.Weights1, 4)!,
            ModelBoneMask = g.ModelBoneMask, RigidMaskBone = g.RigidMaskBone,
        };
    }

    /// <summary>
    /// The weapon's colours: splits the numbered geometries of <paramref name="d"/> in place and returns the picture of each
    /// geometry by name. <paramref name="presetOf"/> gives the colours of the model a geometry belongs to (the part of its name before "/").
    /// </summary>
    public Dictionary<string, Texture> Weapon(Gta6DecodedDrawable d, Func<string, IReadOnlyList<byte[]?>?> presetOf)
    {
        var o = new Dictionary<string, Texture>();
        foreach (var g in d.Geometries.ToList())
        {
            if (Stored(VehiclePaint.SamplerOf(d, g.ShaderIndex, DiffuseParam))) continue;
            if (presetOf(g.Name.Split('/')[0]) is not { } subs) continue;
            foreach (var (sub, piece) in Replace(d, g, subs))
                if (Pick(subs, sub) is { } c) o[piece.Name] = Flat(c);
        }
        return o;
    }

    /// <summary>The same for an assembled ped: <paramref name="partOf"/> gives the outfit part of a shader.</summary>
    public Dictionary<string, Texture> Ped(Gta6DecodedDrawable d, IReadOnlyDictionary<int, LookPart> partOf)
    {
        var o = new Dictionary<string, Texture>();
        foreach (var g in d.Geometries.ToList())
        {
            if (!partOf.TryGetValue(g.ShaderIndex, out var part)) continue;
            bool eyes = part.Drawable.Contains("_eyes", StringComparison.OrdinalIgnoreCase);
            ulong own = VehiclePaint.SamplerOf(d, g.ShaderIndex, DiffuseParam);
            // the picture the item names: a painted (sRGB) one is the colour, a linear one is the shade map
            var skins = part.Skins.Select(s => ulong.TryParse(s.Albedo, System.Globalization.NumberStyles.HexNumber, null, out var h) ? h : 0)
                .Where(h => !Placeholder(h)).ToList();
            ulong painted = skins.FirstOrDefault(IsSrgb);
            if (part.Dye is { Length: >= 3 } dye)
            {
                ulong picture = Stored(own) && IsSrgb(own) ? own : painted, shaded = VehiclePaint.SamplerOf(d, g.ShaderIndex, PackedParam);
                bool cut = (g.RenderBucket & 0x0A) != 0;
                if (Placeholder(shaded)) { shaded = VehiclePaint.SamplerOf(d, g.ShaderIndex, ShadeParam); cut = false; }
                o[g.Name] = (picture != 0 && !Placeholder(picture) ? Dyed(picture, dye) : Placeholder(shaded) ? null : Baked(shaded, cut, new[] { dye }, 0)) ?? Flat(dye);
                continue;
            }
            if (painted != 0 && (eyes || !Stored(own)))
            {
                if (_textures?.Invoke(painted) is { } t) { o[g.Name] = t; continue; }
            }
            if (PedLook.IsAnimal(part.Drawable) && Stored(own) && !IsSrgb(own) && part.Tint is { Rows.Length: >= 3 } coat
                && uint.TryParse(coat.Palette, System.Globalization.NumberStyles.HexNumber, null, out var ch) && _palette?.Invoke(ch) is { } fur && Coat(own, fur, ch, coat.Rows) is { } painting)
            {
                o[g.Name] = painting;
                continue;
            }
            // a painted (sRGB) base picture is the colour; a linear one (watches, rings) is a shade map with masks in R and B
            bool ownShade = !eyes && part.Slot != "head" && !part.Slot.StartsWith("body", StringComparison.Ordinal) && !Placeholder(own) && !IsSrgb(own);
            if (Stored(own) && !ownShade) continue;
            ulong packed = VehiclePaint.SamplerOf(d, g.ShaderIndex, PackedParam), spec2 = VehiclePaint.SamplerOf(d, g.ShaderIndex, ShadeParam);
            ulong shade = ownShade ? own : !Placeholder(packed) ? packed : skins.FirstOrDefault(h => !IsSrgb(h)) is var linear && linear != 0 ? linear
                : !Placeholder(spec2) ? spec2 : 0;
            bool alpha = shade == packed && (g.RenderBucket & 0x0A) != 0;
            if (part.PresetColours.Any(c => c != null))
            {
                ulong ids = VehiclePaint.SamplerOf(d, g.ShaderIndex, MaterialIdParam);
                if (Stored(ids) && Baked(shade, alpha, part.PresetColours, ids) is { } t) { o[g.Name] = t; continue; }
                foreach (var (sub, piece) in Replace(d, g, part.PresetColours))
                    if (Pick(part.PresetColours, sub) is { } c) o[piece.Name] = Baked(shade, alpha, new[] { c }, 0) ?? Flat(c);
            }
            else if (part.Colour is { Length: >= 3 } flat) o[g.Name] = Baked(shade, alpha, new[] { flat }, 0) ?? Flat(flat);
            else if (part.Tint is { } tint && tint.Rows.Length > 0 && tint.Rows[0] != 255
                && uint.TryParse(tint.Palette, System.Globalization.NumberStyles.HexNumber, null, out var ph) && _palette?.Invoke(ph) is { } pal
                && RowCounts(ph, pal.Sample(tint.Rows[0], 128), part.ColourTag))
                o[g.Name] = Tinted(shade, alpha, pal, ph, tint.Rows[0]) ?? Flat(pal.Sample(tint.Rows[0], 128));
            else if (PedTint.ColourWords.FirstOrDefault(w => w.Word == part.ColourTag).Rgb is { } word)
                o[g.Name] = Baked(shade, alpha, new[] { word }, 0) ?? Flat(word);
            else if (shade != 0 && Baked(shade, alpha, new[] { new byte[] { 125, 125, 125 } }, 0) is { } grey) o[g.Name] = grey;
        }
        return o;
    }

    /// <summary>The colour (linear) of each geometry of an animal at a texture coordinate, or null for one without a picture.</summary>
    public IReadOnlyList<Func<Vector2, Vector4>?> Coats(PedAssemblyResult body)
    {
        var painted = Ped(body.Drawable, body.ShaderParts);
        return body.Drawable.Geometries.Select(g =>
        {
            Pixels? p = painted.TryGetValue(g.Name, out var t) ? Read(t) : VehiclePaint.SamplerOf(body.Drawable, g.ShaderIndex, DiffuseParam) is var own && !Placeholder(own) ? Read(own) : null;
            return p is null ? null : (Func<Vector2, Vector4>)(uv => At(p, uv));
        }).ToList();
    }

    static Vector4 At(Pixels p, Vector2 uv)
    {
        int x = Math.Clamp((int)((uv.X - MathF.Floor(uv.X)) * p.W), 0, p.W - 1), y = Math.Clamp((int)((uv.Y - MathF.Floor(uv.Y)) * p.H), 0, p.H - 1), i = (y * p.W + x) * 4;
        static float Linear(byte b) => b / 255f is var c && c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        return new Vector4(Linear(p.Rgba[i]), Linear(p.Rgba[i + 1]), Linear(p.Rgba[i + 2]), 1f);
    }

    static readonly uint GenericClean = Vanta.Games.GTA6.Integration.Names.NameHash.Joaat("ped_tint_generic_clean");

    /// <summary>
    /// Rows of <c>ped_tint_generic_clean</c> are often placeholders the game fills at run time: such a row counts only when it
    /// is the colour the item's colour tag names (or the item has no tag).
    /// </summary>
    public static bool RowCounts(uint palette, byte[] colour, string? tag) =>
        palette != GenericClean || tag is null || PedTint.NearestWord(colour) == tag;

    static List<(int Sub, Gta6DecodedGeometry Geometry)> Replace(Gta6DecodedDrawable d, Gta6DecodedGeometry g, IReadOnlyList<byte[]?> subs)
    {
        var pieces = Split(g, subs);
        if (pieces.Count == 1) return pieces;
        int at = d.Geometries.IndexOf(g);
        d.Geometries.RemoveAt(at);
        d.Geometries.InsertRange(at, pieces.Select(p => p.Geometry));
        return pieces;
    }

    bool Stored(ulong h) => h != 0 && _byHash != null && _byHash.ContainsKey(h);
    bool Placeholder(ulong h) => !Stored(h) || _byHash![h].TextureInfo is { Width: <= 8, Height: <= 8 };
    bool IsSrgb(ulong h) => _byHash != null && _byHash.TryGetValue(h, out var e) && e.TextureInfo?.DxgiFormat is 29 or 72 or 75 or 78 or 91 or 99;

    Pixels? Read(ulong h)
    {
        if (_pixels.TryGetValue(h, out var p)) return p;
        try
        {
            if (_textures?.Invoke(h) is { } t) p = Read(t);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException or NotSupportedException) { }
        return _pixels[h] = p;
    }

    static Pixels? Read(Texture t)
    {
        if (DDSIO.GetPixels(t, 0) is not { } bgra || bgra.Length < t.Width * t.Height * 4) return null;
        var rgba = bgra.AsSpan(0, t.Width * t.Height * 4).ToArray();
        for (int i = 0; i < rgba.Length; i += 4) (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
        return new Pixels(t.Width, t.Height, rgba);
    }

    Texture Flat(byte[] c)
    {
        string key = $"flat {c[0]:x2}{c[1]:x2}{c[2]:x2}";
        return _baked.TryGetValue(key, out var t) && t != null ? t : (_baked[key] = Make(key, new Pixels(1, 1, new[] { c[0], c[1], c[2], (byte)255 })))!;
    }

    /// <summary>The shade map (G / 125) times the colour, chosen per texel by <paramref name="ids"/> when given.</summary>
    Texture? Baked(ulong shade, bool alpha, IReadOnlyList<byte[]?> subs, ulong ids)
    {
        if (shade == 0) return null;
        string key = $"{shade:x16} {alpha} {ids:x16} {string.Join(",", subs.Select(c => c == null ? "-" : Convert.ToHexString(c)))}";
        if (_baked.TryGetValue(key, out var t)) return t;
        if (Read(shade) is not { } s) return _baked[key] = null;
        return _baked[key] = Make(key, Bake(s, subs, ids != 0 ? Read(ids) : null, alpha));
    }

    public static Pixels Bake(Pixels shade, IReadOnlyList<byte[]?> subs, Pixels? ids, bool alpha)
    {
        var colours = Enumerable.Range(0, 8).Select(i => Pick(subs, i) ?? new byte[] { 255, 255, 255 }).ToArray();
        var o = new byte[shade.W * shade.H * 4];
        for (int y = 0; y < shade.H; y++)
            for (int x = 0; x < shade.W; x++)
            {
                int i = (y * shade.W + x) * 4, sub = 0;
                if (ids != null) sub = Math.Min(7, (ids.Rgba[(y * ids.H / shade.H * ids.W + x * ids.W / shade.W) * 4] * 63 + 127) / 255);
                float g = shade.Rgba[i + 1] / PlainShade;
                var c = colours[sub];
                for (int k = 0; k < 3; k++) o[i + k] = (byte)Math.Min(255f, c[k] * g);
                o[i + 3] = alpha ? shade.Rgba[i + 3] : (byte)255;
            }
        return new Pixels(shade.W, shade.H, o);
    }

    /// <summary>A painted picture in another colour: its light and dark around their mean, times the colour.</summary>
    Texture? Dyed(ulong picture, byte[] colour)
    {
        string key = $"{picture:x16} dye {colour[0]:x2}{colour[1]:x2}{colour[2]:x2}";
        if (_baked.TryGetValue(key, out var t)) return t;
        return _baked[key] = Read(picture) is { } s ? Make(key, Dye(s, colour)) : null;
    }

    public static Pixels Dye(Pixels picture, byte[] colour)
    {
        static float Light(ReadOnlySpan<byte> p) => .2126f * p[0] + .7152f * p[1] + .0722f * p[2];
        double sum = 0, weight = 0;
        for (int i = 0; i < picture.Rgba.Length; i += 4) { sum += Light(picture.Rgba.AsSpan(i, 3)) * picture.Rgba[i + 3]; weight += picture.Rgba[i + 3]; }
        float mean = weight > 0 ? Math.Max(1f, (float)(sum / weight)) : 128f;
        var o = new byte[picture.Rgba.Length];
        for (int i = 0; i < o.Length; i += 4)
        {
            float f = Light(picture.Rgba.AsSpan(i, 3)) / mean;
            for (int k = 0; k < 3; k++) o[i + k] = (byte)Math.Min(255f, colour[k] * f);
            o[i + 3] = picture.Rgba[i + 3];
        }
        return new Pixels(picture.W, picture.H, o);
    }

    Texture? Tinted(ulong shade, bool alpha, Palette pal, uint palette, byte row)
    {
        if (shade == 0) return null;
        string key = $"{shade:x16} {alpha} tint {palette:x8} {row}";
        if (_baked.TryGetValue(key, out var t)) return t;
        if (Read(shade) is not { } s) return _baked[key] = null;
        var rgba = PedTint.Bake(s.Rgba, (pal, row));
        if (alpha) for (int i = 3; i < rgba.Length; i += 4) rgba[i] = s.Rgba[i];
        return _baked[key] = Make(key, new Pixels(s.W, s.H, rgba));
    }

    /// <summary>The coat of an animal, whose base picture is no colour but a tone (G) and where the second (R) and third (B) colours go.</summary>
    Texture? Coat(ulong picture, Palette pal, uint palette, byte[] rows)
    {
        string key = $"{picture:x16} coat {palette:x8} {rows[0]} {rows[1]} {rows[2]}";
        if (_baked.TryGetValue(key, out var t)) return t;
        return _baked[key] = Read(picture) is { } s ? Make(key, Coat(s, pal, rows)) : null;
    }

    public static Pixels Coat(Pixels picture, Palette pal, byte[] rows)
    {
        // 255 = a colour the coat does not have
        var ramps = rows.Take(3).Select(row => row == 255 ? null : Enumerable.Range(0, 256).Select(v => pal.Sample(row, (byte)v)).ToArray()).ToArray();
        var o = new byte[picture.Rgba.Length];
        for (int i = 0; i + 3 < o.Length; i += 4)
        {
            byte tone = picture.Rgba[i + 1];
            for (int k = 0; k < 3; k++)
            {
                float c = ramps[0]?[tone][k] ?? tone;
                if (ramps[1] is { } second) c += (second[tone][k] - c) * picture.Rgba[i] / 255f;
                if (ramps[2] is { } third) c += (third[tone][k] - c) * picture.Rgba[i + 2] / 255f;
                o[i + k] = (byte)MathF.Round(c);
            }
            o[i + 3] = 255;
        }
        return new Pixels(picture.W, picture.H, o);
    }

    static Texture Make(string name, Pixels p)
    {
        var bgra = (byte[])p.Rgba.Clone();
        for (int i = 0; i < bgra.Length; i += 4) (bgra[i], bgra[i + 2]) = (bgra[i + 2], bgra[i]);
        return Texture.Create(name, (ushort)p.W, (ushort)p.H, TextureFormat.A8R8G8B8, bgra, genmips: p.W > 1, TextureSamplerPreset.AnisotropicWrap);
    }
}
