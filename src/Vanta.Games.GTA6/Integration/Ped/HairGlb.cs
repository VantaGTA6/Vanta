using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Vanta.Games.GTA6.Integration.Ped;

// Strand hair as glTF (`<character>.hair.glb`). Layout: one node + mesh per groom piece named `{slot}_{groom offset:x}`, primitive mode 1 (LINES)
// with segments (s*k+j, s*k+j+1) so no segment joins two strands; per point POSITION (glTF Y-up = rage(x, z, -y)),
// TEXCOORD_0 = the strand's root UV, _WIDTH / _CLUMP / _VARIANT float scalars and COLOR_0 linear RGBA float.
// No skin, no material. Root node `<character>_hair`; scene extras {character, pieces, coordinate_system}.
// Colour: per point from the hair colour presets (HairPresets: presets and ramp), else one stand-in colour.
// Not written: the game's ramp tables, the BM_Head rigid transform of head pieces and the `<piece>_guides` extra pieces.

/// <summary>One groom piece ready to write.</summary>
public sealed class HairPiece
{
    public string Name = "", Slot = "";
    public string? Placeholder;
    public long GroomOffset;
    /// <summary>Points per strand.</summary>
    public int K;
    /// <summary>Strand points in RAGE space (Z-up), strand after strand, K each.</summary>
    public IReadOnlyList<Vector3> Points = Array.Empty<Vector3>();
    /// <summary>Root UV per strand (optional).</summary>
    public IReadOnlyList<Vector2>? RootUv;
    /// <summary>Width (m) per point (optional).</summary>
    public IReadOnlyList<float>? Width;
    public IReadOnlyList<byte>? Variant;
    public IReadOnlyList<uint>? Clump;
    /// <summary>Linear RGBA of every point.</summary>
    public Vector4 Colour = new(0.05f, 0.035f, 0.025f, 1f);
    /// <summary>Where the colour came from ("stand-in" when the game's ramp was not resolved).</summary>
    public string ColourSource = "stand-in";
    /// <summary>Linear RGBA per point (root to tip ramp of the strand's variant), or null to use <see cref="Colour"/> everywhere.</summary>
    public Vector4[]? PointColours;
    /// <summary>The hair colour preset applied (<see cref="ApplyColour"/>), 0 = none.</summary>
    public uint ColourPreset;

    /// <summary>Colour every point from <paramref name="c"/>: linear ramp root to tip, preset of the strand's variant (0..3).</summary>
    public void ApplyColour(HairColourChoice c)
    {
        int n = Strands, k = K;
        var col = new Vector4[n * k];
        for (int s = 0; s < n; s++)
        {
            int v = Variant is { } va && va.Count == n ? va[s] & 3 : 0;
            for (int j = 0; j < k; j++) col[s * k + j] = new Vector4(c.Linear(v, k > 1 ? j / (float)(k - 1) : 0f), 1f);
        }
        PointColours = col;
        Colour = new Vector4(c.Linear(0, 0.5f), 1f);
        ColourPreset = c.Name;
        ColourSource = $"hair preset {c.Name:x8} ({c.Source})";
    }
    /// <summary>For fur: the vertex of the skin (geometry, vertex) each strand grows from. It moves with that vertex.</summary>
    public IReadOnlyList<(int Geometry, int Vertex)>? Skin;
    /// <summary>For fur: half the width (m) it is drawn with at least, so that part of the strands covers the animal; 0 = as hair.</summary>
    public float Broad;
    /// <summary>For fur: the way the skin faces under each strand.</summary>
    public IReadOnlyList<Vector3>? Normals;
    public IReadOnlyList<string>? Bones;
    /// <summary>joaat names of the bones the groom names (its strands hang from them); the preview binds each strand to the nearest.</summary>
    public uint[]? BoneHashes;
    public int Strands => K > 0 ? Points.Count / K : 0;

    /// <summary>A piece from a parsed groom and its grown coat (<see cref="Groom.Coat"/>).</summary>
    public static HairPiece FromGroom(Groom g, GroomCoat coat, string slot, long groomOffset, string? placeholder, IReadOnlyList<string>? bones = null)
    {
        int k = coat.K, n = coat.Strands;
        var uv = new List<Vector2>(n);
        foreach (var (tri, w) in coat.Guides)
        {
            float u = 0, v = 0;
            for (int q = 0; q < 3 && q < tri.Length; q++)
                if (tri[q] < g.RootUv.Length && g.RootUv[tri[q]] is { Length: >= 2 } r) { u += r[0] * w[q]; v += r[1] * w[q]; }
            uv.Add(new Vector2(u, v));
        }
        var width = new float[n * k];
        for (int s = 0; s < n; s++) for (int j = 0; j < k; j++) width[s * k + j] = g.WidthAt(j, k);
        return new HairPiece
        {
            Name = $"{slot}_{groomOffset:x}", Slot = slot, Placeholder = placeholder, GroomOffset = groomOffset, K = k,
            Points = coat.Points, RootUv = g.RootUv.Length > 0 ? uv : null, Width = width,
            Variant = coat.Variants.Count == n ? coat.Variants : null, Clump = coat.Clumps.Count == n ? coat.Clumps : null, Bones = bones,
            BoneHashes = g.Bones.Length > 0 ? g.Bones : null,
        };
    }
}

public static class HairGlb
{
    const string Coords = "units: metres. Source data is RAGE Z-up right-handed; glTF Y-up: glb(x, y, z) = rage(x, z, -y).";

    /// <summary>Write the pieces as one .hair.glb. Returns the total number of points written.</summary>
    public static int Write(string path, string character, IReadOnlyList<HairPiece> pieces)
    {
        var bin = new MemoryStream();
        var views = new List<object>();
        var accessors = new List<object>();
        var meshes = new List<object>();
        var nodes = new List<object>();
        int View(byte[] b, int target)
        {
            while ((bin.Length & 3) != 0) bin.WriteByte(0);
            views.Add(new Dictionary<string, object> { ["buffer"] = 0, ["byteOffset"] = (int)bin.Length, ["byteLength"] = b.Length, ["target"] = target });
            bin.Write(b);
            return views.Count - 1;
        }
        int Acc(int view, int comp, int count, string type, float[]? min = null, float[]? max = null)
        {
            var a = new Dictionary<string, object> { ["bufferView"] = view, ["componentType"] = comp, ["count"] = count, ["type"] = type };
            if (min is not null) a["min"] = min;
            if (max is not null) a["max"] = max;
            accessors.Add(a);
            return accessors.Count - 1;
        }
        int Floats(IReadOnlyList<float> f)
        {
            var b = new byte[f.Count * 4];
            for (int i = 0; i < f.Count; i++) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(i * 4), f[i]);
            return Acc(View(b, 34962), 5126, f.Count, "SCALAR");
        }

        int total = 0;
        var pieceNodes = new List<int>();
        foreach (var p in pieces)
        {
            int k = p.K, n = p.Strands, count = n * k;
            if (count == 0 || k < 2) continue;
            var pos = new byte[count * 12];
            Vector3 mn = new(float.MaxValue), mx = new(float.MinValue);
            for (int i = 0; i < count; i++)
            {
                var r = p.Points[i];
                var v = new Vector3(r.X, r.Z, -r.Y);
                mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v);
                BinaryPrimitives.WriteSingleLittleEndian(pos.AsSpan(i * 12), v.X);
                BinaryPrimitives.WriteSingleLittleEndian(pos.AsSpan(i * 12 + 4), v.Y);
                BinaryPrimitives.WriteSingleLittleEndian(pos.AsSpan(i * 12 + 8), v.Z);
            }
            var attrs = new Dictionary<string, object> { ["POSITION"] = Acc(View(pos, 34962), 5126, count, "VEC3", new[] { mn.X, mn.Y, mn.Z }, new[] { mx.X, mx.Y, mx.Z }) };
            if (p.RootUv is { } ru && ru.Count == n)
            {
                var uv = new byte[count * 8];
                for (int s = 0; s < n; s++)
                    for (int j = 0; j < k; j++)
                    {
                        BinaryPrimitives.WriteSingleLittleEndian(uv.AsSpan((s * k + j) * 8), ru[s].X);
                        BinaryPrimitives.WriteSingleLittleEndian(uv.AsSpan((s * k + j) * 8 + 4), ru[s].Y);
                    }
                attrs["TEXCOORD_0"] = Acc(View(uv, 34962), 5126, count, "VEC2");
            }
            if (p.Width is { } w && w.Count == count) attrs["_WIDTH"] = Floats(w);
            if (p.Clump is { } cl && cl.Count == n) attrs["_CLUMP"] = Floats(Enumerable.Range(0, count).Select(i => (float)cl[i / k]).ToArray());
            if (p.Variant is { } va && va.Count == n) attrs["_VARIANT"] = Floats(Enumerable.Range(0, count).Select(i => (float)va[i / k]).ToArray());
            var col = new byte[count * 16];
            for (int i = 0; i < count; i++)
            {
                var c = p.PointColours is { } pc && pc.Length == count ? pc[i] : p.Colour;
                BinaryPrimitives.WriteSingleLittleEndian(col.AsSpan(i * 16), c.X);
                BinaryPrimitives.WriteSingleLittleEndian(col.AsSpan(i * 16 + 4), c.Y);
                BinaryPrimitives.WriteSingleLittleEndian(col.AsSpan(i * 16 + 8), c.Z);
                BinaryPrimitives.WriteSingleLittleEndian(col.AsSpan(i * 16 + 12), c.W);
            }
            attrs["COLOR_0"] = Acc(View(col, 34962), 5126, count, "VEC4");

            // LINES: (s*k+j, s*k+j+1), never across strands
            var idx = new byte[n * (k - 1) * 2 * 4];
            int q = 0;
            for (int s = 0; s < n; s++)
                for (int j = 0; j + 1 < k; j++)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(idx.AsSpan(q), (uint)(s * k + j)); q += 4;
                    BinaryPrimitives.WriteUInt32LittleEndian(idx.AsSpan(q), (uint)(s * k + j + 1)); q += 4;
                }
            int ia = Acc(View(idx, 34963), 5125, n * (k - 1) * 2, "SCALAR");
            var extras = new Dictionary<string, object?>
            {
                ["slot"] = p.Slot, ["placeholder"] = p.Placeholder, ["groom"] = $"packs.rpf@{p.GroomOffset:x}", ["points_per_strand"] = k,
                ["strands"] = n, ["colour_source"] = p.ColourSource, ["colour_preset"] = p.ColourPreset != 0 ? p.ColourPreset.ToString("x8") : null, ["bones"] = p.Bones,
            };
            meshes.Add(new Dictionary<string, object> { ["name"] = p.Name, ["primitives"] = new[] { new Dictionary<string, object> { ["attributes"] = attrs, ["indices"] = ia, ["mode"] = 1 } }, ["extras"] = extras });
            nodes.Add(new Dictionary<string, object> { ["name"] = p.Name, ["mesh"] = meshes.Count - 1, ["extras"] = extras });
            pieceNodes.Add(nodes.Count - 1);
            total += count;
        }
        nodes.Add(new Dictionary<string, object> { ["name"] = $"{character}_hair", ["children"] = pieceNodes });
        while ((bin.Length & 3) != 0) bin.WriteByte(0);
        var gltf = new Dictionary<string, object>
        {
            ["asset"] = new Dictionary<string, object> { ["version"] = "2.0", ["generator"] = "Vanta" },
            ["scene"] = 0,
            ["scenes"] = new[] { new Dictionary<string, object> { ["nodes"] = new[] { nodes.Count - 1 }, ["extras"] = new Dictionary<string, object> { ["character"] = character, ["pieces"] = pieceNodes.Count, ["coordinate_system"] = Coords } } },
            ["nodes"] = nodes, ["meshes"] = meshes, ["accessors"] = accessors, ["bufferViews"] = views,
            ["buffers"] = new[] { new Dictionary<string, object> { ["byteLength"] = (int)bin.Length } },
        };
        WriteGlb(path, JsonSerializer.SerializeToUtf8Bytes(gltf, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }), bin.ToArray());
        return total;
    }

    internal static void WriteGlb(string path, byte[] json, byte[] bin)
    {
        int jl = (json.Length + 3) & ~3;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var f = File.Create(path);
        using var w = new BinaryWriter(f);
        w.Write(0x46546C67u); w.Write(2u); w.Write((uint)(12 + 8 + jl + 8 + bin.Length));
        w.Write((uint)jl); w.Write(0x4E4F534Au); w.Write(json); for (int i = json.Length; i < jl; i++) w.Write((byte)' ');
        w.Write((uint)bin.Length); w.Write(0x004E4942u); w.Write(bin);
    }
}
