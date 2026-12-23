#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Vehicles;

namespace Vanta.Games.GTA6;

/// <summary>A lamp of the vehicle: its kind, bone, colour (linear) and strength, and the light pattern steps that drive it.</summary>
public sealed record VehicleLamp(string Category, string Bone, Vector3 Rgb, float Strength, VehLampStep[]? Steps, float Speed, ulong Clock);

/// <summary>
/// Vehicle lamps. A lamp is the part of a lamp-shader mesh on a lamp bone (headlight_l, taillight_r, indicator_lf,
/// siren1...): the kind comes from the bone name, the colour from the kind. Light patterns (indicators, sirens, strobes)
/// are steps on a waveform atlas: track k of the atlas is a row of brightness over time.
/// </summary>
public static class VehicleLights
{
    /// <summary>Effect hashes of the vehicle lamp shaders.</summary>
    public static readonly HashSet<uint> LampEffects = new()
    { 0x29648098, 0x5a693bbe, 0x17f62112, 0x03b27476, 0x4f1964cc, 0x389206d1, 0x31212453, 0xc53bc240, 0x0e371966 };

    /// <summary>The lamp kind of a bone, its colour (linear) and strength; null when the bone is not a lamp.</summary>
    public static (string Category, Vector3 Rgb, float Strength)? Classify(string bone)
    {
        var n = (bone ?? "").ToLowerInvariant();
        bool Has(params string[] s) => s.Any(n.Contains);
        if (n.Length == 0 || Has("case", "housing", "mount", "base", "bracket")) return null;
        if (n.StartsWith("headlight") || Has("lowbeam")) return ("head", new(1f, 0.95f, 0.85f), 5f);
        if (Has("highbeam")) return ("high", new(1f, 0.97f, 0.90f), 6.5f);
        if (Has("drl", "daytime", "runninglight") || n.StartsWith("extralight")) return ("day", new(1f, 0.98f, 0.94f), 3.5f);
        if (Has("foglight", "auxlight")) return ("fog", new(1f, 0.92f, 0.72f), 4.5f);
        if (n.StartsWith("taillight")) return ("tail", new(1f, 0.06f, 0.03f), 4f);
        if (n.StartsWith("brakelight") || n.StartsWith("breaklight") || Has("highbrake")) return ("brake", new(1f, 0.04f, 0.02f), 6f);
        if (Has("reverselight")) return ("reverse", new(0.95f, 0.97f, 1f), 4f);
        if (Has("indicator", "blinker"))
            return (n.EndsWith("_r") || Has("_rf", "_rr", "_r_") ? "right" : "left", new(1f, 0.42f, 0.02f), 4.5f);
        if (Has("dashglow", "dials", "interiorlight", "bootlight", "platelight")) return ("interior", new(0.92f, 0.96f, 1f), 2.5f);
        if (Has("navlight", "taxilight", "neon"))
            return ("nav", Has("navlight") && n.Contains("_r") ? new(0.05f, 1f, 0.12f) : Has("navlight") && n.Contains("_l") ? new(1f, 0.06f, 0.04f) : new(1f, 0.85f, 0.35f), 4f);
        if (n.StartsWith("siren"))
        {
            var digits = new string(n.Skip(5).TakeWhile(char.IsDigit).ToArray());
            int k = int.TryParse(digits, out var v) ? v : 1;
            return ("siren", k % 2 == 1 ? new(1f, 0.05f, 0.03f) : new(0.05f, 0.25f, 1f), 6.5f);
        }
        return null;
    }

    /// <summary>
    /// Split every lamp-shader geometry by lamp bone: the triangles on one lamp bone become a geometry of their own with a
    /// copy of the shader (new shader index from <paramref name="firstShader"/>), so each lamp can be lit alone. The steps
    /// of <paramref name="patterns"/> that name a lamp's bone are attached to it (the first animated ones win).
    /// Returns the lamps by shader index.
    /// </summary>
    public static Dictionary<int, VehicleLamp> SplitLamps(Gta6DecodedDrawable d, IEnumerable<VehPattern> patterns, int firstShader)
    {
        var lamps = new Dictionary<int, VehicleLamp>();
        var bones = d.Skeleton?.Bones;
        if (bones == null || bones.Count == 0) return lamps;
        var byHash = new Dictionary<uint, int>();
        for (int i = 0; i < bones.Count; i++) byHash.TryAdd(NameHash.Joaat((bones[i].Name ?? "").ToLowerInvariant()), i);
        var steps = new Dictionary<uint, (VehLampStep[] Steps, float Speed, ulong Clock)>();
        foreach (var p in patterns)
            foreach (var l in p.Lamps)
            {
                bool animated = l.Steps.Any(s => s.Track > 1);
                if (!steps.TryGetValue(l.Bone, out var have) || (animated && !have.Steps.Any(s => s.Track > 1)))
                    steps[l.Bone] = (l.Steps, p.Speed, p.Clock);
            }

        int next = firstShader;
        var output = new List<Gta6DecodedGeometry>();
        foreach (var g in d.Geometries)
        {
            if (!d.ShaderRecords.TryGetValue(g.ShaderIndex, out var rec) || !LampEffects.Contains(rec.EffectHash)
                || g.Joints0 == null || g.Joints0.Length != g.Positions.Length * 4)
            { output.Add(g); continue; }
            var map = Gta6GltfConverter.JointMap(g, bones.Count, byHash, new List<string>());
            int BoneOf(int v)
            {
                int j = g.Joints0![v * 4];
                if (map != null) j = j < map.Length ? map[j] : -1;
                return j >= 0 && j < bones.Count ? j : -1;
            }
            var groups = new Dictionary<int, List<ushort>>();
            var rest = new List<ushort>();
            for (int t = 0; t + 2 < g.Indices.Length; t += 3)
            {
                int b = BoneOf(g.Indices[t]);
                var list = b >= 0 && Classify(bones[b].Name) != null ? (groups.TryGetValue(b, out var l) ? l : groups[b] = new List<ushort>()) : rest;
                list.Add(g.Indices[t]); list.Add(g.Indices[t + 1]); list.Add(g.Indices[t + 2]);
            }
            if (groups.Count == 0) { output.Add(g); continue; }
            if (rest.Count > 0) output.Add(With(g, rest.ToArray(), g.ShaderIndex, g.Name));
            foreach (var (b, idx) in groups.OrderBy(x => x.Key))
            {
                var c = Classify(bones[b].Name)!.Value;
                int si = next++;
                CloneShader(d, g.ShaderIndex, si);
                output.Add(With(g, idx.ToArray(), si, $"{g.Name}#{bones[b].Name}"));
                var st = steps.TryGetValue(NameHash.Joaat(bones[b].Name.ToLowerInvariant()), out var s) ? s : default;
                lamps[si] = new VehicleLamp(c.Category, bones[b].Name, c.Rgb, c.Strength, st.Steps, st.Speed, st.Clock);
            }
        }
        d.Geometries.Clear();
        d.Geometries.AddRange(output);
        return lamps;
    }

    static Gta6DecodedGeometry With(Gta6DecodedGeometry g, ushort[] idx, int shader, string name) => new()
    {
        Name = name, LodIndex = g.LodIndex, NativeModelIndex = g.NativeModelIndex, NativeModelMask = g.NativeModelMask,
        NativeModelGeometryCount = g.NativeModelGeometryCount, GeomIndex = g.GeomIndex, ShaderIndex = shader, RenderBucket = g.RenderBucket,
        MinorAxis = g.MinorAxis, Positions = g.Positions, Normals = g.Normals, Tangents = g.Tangents, NormalsFromGame = g.NormalsFromGame,
        Uv0 = g.Uv0, Colors0 = g.Colors0, Colors1 = g.Colors1, Regions = g.Regions, Uv1 = g.Uv1, Uv2 = g.Uv2, Uv3 = g.Uv3, Indices = idx,
        HasSkinning = g.HasSkinning, BonePalette = g.BonePalette, Joints0 = g.Joints0, Weights0 = g.Weights0, Joints1 = g.Joints1, Weights1 = g.Weights1,
        ModelBoneMask = g.ModelBoneMask, RigidMaskBone = g.RigidMaskBone,
    };

    /// <summary>Copy shader <paramref name="from"/>'s records to a new index.</summary>
    public static void CloneShader(Gta6DecodedDrawable d, int from, int to)
    {
        if (d.ShaderSamplers.TryGetValue(from, out var s)) d.ShaderSamplers[to] = new Dictionary<int, ulong>(s);
        if (d.ShaderEffects.TryGetValue(from, out var e)) d.ShaderEffects[to] = e;
        if (d.ShaderRecords.TryGetValue(from, out var r)) d.ShaderRecords[to] = r;
        if (d.TwoLayerParameters.TryGetValue(from, out var tl)) d.TwoLayerParameters[to] = tl;
        if (d.StandardDirtConstants.TryGetValue(from, out var sd)) d.StandardDirtConstants[to] = sd;
        if (d.StandardPrimaryPbrControls.Contains(from)) d.StandardPrimaryPbrControls.Add(to);
        if (d.FourLayerUv.TryGetValue(from, out var fu)) d.FourLayerUv[to] = fu;
        if (d.FourLayerHeight.TryGetValue(from, out var fh)) d.FourLayerHeight[to] = fh;
        if (d.FourLayerTint.TryGetValue(from, out var ft)) d.FourLayerTint[to] = ft;
    }

    /// <summary>True when the toggles light a lamp of this kind (before blinking).</summary>
    public static bool Active(string category, VehicleEffects e) => category switch
    {
        "head" or "tail" or "day" or "nav" => e.Lights,
        "interior" => e.Lights,
        "brake" => e.Brakes,
        "left" or "right" => e.Indicators,
        "siren" => e.Sirens,
        _ => false,
    };

    /// <summary>
    /// Brightness (0..1) of a lamp at time <paramref name="t"/> seconds: steady for plain lamps; indicators and sirens
    /// follow their pattern on the waveform atlas when there is one, else a blink (indicators) or an alternating flash
    /// (sirens, odd and even lamps opposite).
    /// </summary>
    public static float Level(VehicleLamp lamp, VehicleEffects e, double t, Func<ulong, LightAtlas?>? atlas)
    {
        if (!Active(lamp.Category, e)) return 0;
        if (lamp.Category is not ("left" or "right" or "siren")) return 1;
        if (lamp.Steps is { Length: > 0 } st && st.Any(s => s.Track > 1) && atlas?.Invoke(lamp.Clock) is { } a)
        {
            float m = 0;
            foreach (var s in st) m = MathF.Max(m, a.Sample(s.Track, t, lamp.Speed, s.Offset));
            return m;
        }
        if (lamp.Category == "siren")
        {
            bool odd = lamp.Rgb.X > lamp.Rgb.Z;
            return (int)(t * 4) % 2 == (odd ? 0 : 1) ? 1 : 0;
        }
        return t % 0.75 < 0.4 ? 1 : 0;
    }
}

/// <summary>A light-pattern waveform atlas: track k is the row 12k + 2 from the bottom, 30 columns a second.</summary>
public sealed class LightAtlas
{
    readonly float[] _v;
    public int Width { get; }
    public int Height { get; }

    /// <summary>From RGBA (sRGB) pixels: brightness is the largest linear channel.</summary>
    public LightAtlas(byte[] rgba, int width, int height)
    {
        Width = width; Height = height;
        _v = new float[width * height];
        for (int i = 0; i < _v.Length && i * 4 + 2 < rgba.Length; i++)
        {
            byte m = Math.Max(rgba[i * 4], Math.Max(rgba[i * 4 + 1], rgba[i * 4 + 2]));
            float c = m / 255f;
            _v[i] = c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
        }
    }

    public float Sample(int track, double t, float speed, float offset)
    {
        if (track <= 0) return 0;
        int fb = track * 12 + 2;
        if (fb >= Height) return 0;
        int y = Height - 1 - fb;
        double px = ((t * (speed > 0 ? speed : 1) - offset) * 30) % Width;
        if (px < 0) px += Width;
        int x0 = (int)px;
        float f = (float)(px - x0);
        return _v[y * Width + x0 % Width] * (1 - f) + _v[y * Width + (x0 + 1) % Width] * f;
    }
}
