#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.World;

/// <summary>Ground triangles as a GLB: one primitive and one plain material per surface, Y up, metres.</summary>
public static class GroundGlb
{
    public static void Write(string path, string name, IEnumerable<(string Surface, uint Colour, IReadOnlyList<Vector3> Corners)> surfaces)
    {
        var bin = new MemoryStream();
        List<object> views = new(), accessors = new(), materials = new(), primitives = new();
        int Vectors(IReadOnlyList<Vector3> v, bool box)
        {
            int at = (int)bin.Length;
            Vector3 lo = new(float.MaxValue), hi = new(float.MinValue);
            Span<byte> b = stackalloc byte[12];
            foreach (var p in v)
            {
                var y = new Vector3(p.X, p.Z, -p.Y);
                lo = Vector3.Min(lo, y); hi = Vector3.Max(hi, y);
                BitConverter.TryWriteBytes(b, y.X); BitConverter.TryWriteBytes(b[4..], y.Y); BitConverter.TryWriteBytes(b[8..], y.Z);
                bin.Write(b);
            }
            views.Add(new Dictionary<string, object> { ["buffer"] = 0, ["byteOffset"] = at, ["byteLength"] = 12 * v.Count, ["target"] = 34962 });
            var a = new Dictionary<string, object> { ["bufferView"] = views.Count - 1, ["componentType"] = 5126, ["count"] = v.Count, ["type"] = "VEC3" };
            if (box) { a["min"] = new[] { lo.X, lo.Y, lo.Z }; a["max"] = new[] { hi.X, hi.Y, hi.Z }; }
            accessors.Add(a);
            return accessors.Count - 1;
        }

        foreach (var (surface, colour, corners) in surfaces)
        {
            if (corners.Count < 3) continue;
            var normals = new Vector3[corners.Count];
            for (int i = 0; i + 2 < corners.Count; i += 3) normals[i] = normals[i + 1] = normals[i + 2] = Normal(corners[i], corners[i + 1], corners[i + 2]);
            float C(int shift) => ((colour >> shift) & 255) / 255f;
            materials.Add(new Dictionary<string, object>
            {
                ["name"] = surface, ["doubleSided"] = true,
                ["pbrMetallicRoughness"] = new Dictionary<string, object> { ["baseColorFactor"] = new[] { C(16), C(8), C(0), 1f }, ["metallicFactor"] = 0f, ["roughnessFactor"] = 1f },
            });
            primitives.Add(new Dictionary<string, object>
            {
                ["attributes"] = new Dictionary<string, object> { ["POSITION"] = Vectors(corners, true), ["NORMAL"] = Vectors(normals, false) },
                ["material"] = materials.Count - 1,
            });
        }
        if (primitives.Count == 0) throw new InvalidOperationException("Nothing to save.");
        HairGlb.WriteGlb(path, JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["asset"] = new Dictionary<string, object> { ["version"] = "2.0", ["generator"] = "Vanta" },
            ["scene"] = 0,
            ["scenes"] = new[] { new Dictionary<string, object> { ["nodes"] = new[] { 0 } } },
            ["nodes"] = new[] { new Dictionary<string, object> { ["name"] = name, ["mesh"] = 0 } },
            ["meshes"] = new[] { new Dictionary<string, object> { ["name"] = name, ["primitives"] = primitives } },
            ["materials"] = materials, ["accessors"] = accessors, ["bufferViews"] = views,
            ["buffers"] = new[] { new Dictionary<string, object> { ["byteLength"] = (int)bin.Length } },
        }), bin.ToArray());
    }

    public static Vector3 Normal(Vector3 a, Vector3 b, Vector3 c)
    {
        var n = Vector3.Cross(b - a, c - a);
        return n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitZ;
    }
}
