using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

/// <summary>Compara os fios gerados em C# com o <c>lucia.hair.glb</c> que a referencia escreveu (line strips; posicoes em glTF Y-up: x, z, -y).</summary>
public class GroomGlbTests
{
    sealed record Prim(string Name, Vector3[] Pos, int Count);

    static List<Prim> ReadGlb(string path)
    {
        var b = File.ReadAllBytes(path);
        int jl = (int)BitConverter.ToUInt32(b, 12);
        using var doc = JsonDocument.Parse(b.AsMemory(20, jl));
        var root = doc.RootElement;
        int binStart = 20 + jl + 8; // chunk 2: length(4) type(4) data
        var bin = b.AsSpan(binStart);
        var views = root.GetProperty("bufferViews").EnumerateArray().ToList();
        var accs = root.GetProperty("accessors").EnumerateArray().ToList();
        var meshes = root.GetProperty("meshes").EnumerateArray().ToList();
        var o = new List<Prim>();
        foreach (var m in meshes)
        {
            var name = m.TryGetProperty("name", out var n) ? n.GetString()! : "";
            foreach (var p in m.GetProperty("primitives").EnumerateArray())
            {
                var acc = accs[p.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                var view = views[acc.GetProperty("bufferView").GetInt32()];
                int off = (view.TryGetProperty("byteOffset", out var vo) ? vo.GetInt32() : 0) + (acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0);
                int cnt = acc.GetProperty("count").GetInt32();
                int stride = view.TryGetProperty("byteStride", out var bs) ? bs.GetInt32() : 12;
                var pos = new Vector3[cnt];
                for (int i = 0; i < cnt; i++)
                {
                    int q = binStart + off + i * stride;
                    pos[i] = new Vector3(BitConverter.ToSingle(b, q), BitConverter.ToSingle(b, q + 4), BitConverter.ToSingle(b, q + 8));
                }
                o.Add(new Prim(name, pos, cnt));
            }
        }
        return o;
    }

    [SkippableFact]
    public void Lucia_GrownStrands_MatchTheReferenceHairGlb()
    {
        PedRef.Require("outfit.log");
        var glbPath = PedRef.Path_("lucia.hair.glb");
        Skip.IfNot(File.Exists(glbPath), "lucia.hair.glb ausente");
        var prims = ReadGlb(glbPath);
        int compared = 0, strands = 0;
        double maxErr = 0;
        foreach (var piece in PedRef.LuciaHair())
        {
            var prim = prims.FirstOrDefault(p => p.Name == piece.Name);
            Assert.NotNull(prim);
            var res = PedResource.Load(Path.Combine(TestEnv.GameDir, "packs.rpf"), piece.Offset);
            var g = Groom.Parse(res.Sys, res.Gfx);
            var coat = g.Coat(1f);
            Assert.Equal(piece.Written, coat.Strands);
            // a referencia escreve os mesmos pontos (sem reamostrar: --hair-points 0), um fio apos o outro
            Assert.Equal(coat.Points.Count, prim!.Count);
            for (int i = 0; i < coat.Points.Count; i++)
            {
                var p = coat.Points[i]; var q = prim.Pos[i];
                double e = Math.Max(Math.Abs(p.X - q.X), Math.Max(Math.Abs(p.Z - q.Y), Math.Abs(-p.Y - q.Z)));
                if (e > maxErr) maxErr = e;
                compared++;
            }
            strands += coat.Strands;
        }
        Assert.Equal(27268, strands);
        Assert.Equal(1086290, compared);
        Assert.True(maxErr < 1e-6, $"erro maximo {maxErr} em {compared} pontos");
    }
}


