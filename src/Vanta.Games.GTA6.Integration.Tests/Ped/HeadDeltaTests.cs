using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Vanta.Games.GTA6.Integration.Names;
using Vanta.Games.GTA6.Integration.Ped;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Ped;

public class HeadDeltaTests
{
    [Fact]
    public void Decode_ReadsBaseStepAndQuantisedOffsets()
    {
        // buffer: u32 1, base (1, 2, 3), step (0.5, 0.25, 0.125), um delta com q = x 0x010203 | y 0x0405 06 | z 0x0007
        var g = new byte[0x28];
        BitConverter.GetBytes(1u).CopyTo(g, 0);
        BitConverter.GetBytes(1f).CopyTo(g, 4); BitConverter.GetBytes(2f).CopyTo(g, 8); BitConverter.GetBytes(3f).CopyTo(g, 12);
        BitConverter.GetBytes(0.5f).CopyTo(g, 0x10); BitConverter.GetBytes(0.25f).CopyTo(g, 0x14); BitConverter.GetBytes(0.125f).CopyTo(g, 0x18);
        // x = ((q>>16 & 0xffff) << 8) | (q & 0xff) ; y = ((q>>32 & 0xffff) << 8) | (q>>8 & 0xff) ; z = q>>48
        ulong q = (4UL << 48) | (0x0002UL << 32) | (0x0001UL << 16) | (0x07UL << 8) | 0x03UL;
        BitConverter.GetBytes(q).CopyTo(g, 0x20);
        var r = new PedResource { Sys = new byte[0x90], Gfx = g };
        var d = HeadDelta.Decode(r, 1)[0];
        Assert.Equal(((0x0001 << 8) | 0x03) * 0.5f + 1f, d.X);
        Assert.Equal(((0x0002 << 8) | 0x07) * 0.25f + 2f, d.Y);
        Assert.Equal(4 * 0.125f + 3f, d.Z);
        Assert.Throws<InvalidOperationException>(() => HeadDelta.Decode(r, 2));
    }

    [Fact]
    public void Offsets_MatchByUv_AndDropFarOnes()
    {
        var bp = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(2, 0, 0) };
        var uv = new[] { new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(1, 1) };
        var hp = new[] { new Vector3(0.01f, 0, 0), new Vector3(1, 0.02f, 0), new Vector3(2, 0, 9f) };
        var o = HeadDelta.Offsets((bp, uv), (hp, uv));
        Assert.Equal(new Vector3(0.01f, 0, 0), o[0]);
        Assert.Equal(new Vector3(0, 0.02f, 0), o[1]);
        Assert.Null(o[2]); // 9 m: nao e um deslocamento de cabeca
        var applied = HeadDelta.Apply(new[] { new Vector3(1, 1, 1) }, new[] { new Vector3(0.5f, 0, -1) });
        Assert.Equal(new Vector3(1.5f, 1, 0), applied[0]);
    }

    /// <summary>Todos os deltas LOD0 e uma amostra dos outros LODs que a exportacao de referencia listou: mesmo recurso, vertices e hash da cabeca-base.</summary>
    [SkippableFact]
    public void ReferenceIndex_Deltas_AreRecognisedAndDecode()
    {
        PedRef.Require("outfit.log");
        var index = Path.Combine(PedRef.Dir, "hd", "head_deltas", "packs", "index.jsonl");
        Skip.IfNot(File.Exists(index), "index.jsonl do head-deltas ausente");
        var rows = File.ReadLines(index).Where(l => l.Length > 0).Select(l => JsonDocument.Parse(l).RootElement.Clone()).ToList();
        Assert.Equal(6757, rows.Count);
        var pack = Path.Combine(TestEnv.GameDir, "packs.rpf");
        var sample = rows.Where(r => r.GetProperty("lod").GetInt32() == 0).Concat(rows.Where((r, i) => r.GetProperty("lod").GetInt32() != 0 && i % 25 == 0)).ToList();
        int lod0 = 0, baseOk = 0;
        double maxAbs = 0;
        foreach (var r in sample)
        {
            long off = Convert.ToInt64(r.GetProperty("id").GetString()!.Split('@')[1], 16);
            int v = r.GetProperty("vertices").GetInt32();
            var res = PedResource.Load(pack, off);
            Assert.True(HeadDelta.IsDelta(res), $"{off:x}: nao e delta");
            Assert.True(HeadDelta.Capacity(res) >= v, $"{off:x}: capacidade");
            var d = HeadDelta.Decode(res, v);
            Assert.Equal(v, d.Length);
            foreach (var p in d) { Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)); maxAbs = Math.Max(maxAbs, Math.Max(Math.Abs(p.X), Math.Max(Math.Abs(p.Y), Math.Abs(p.Z)))); }
            if (r.GetProperty("lod").GetInt32() == 0)
            {
                lod0++;
                // o hash da base na pagina de sistema e o joaat do nome da cabeca-base que a referencia listou
                Assert.True(HeadDelta.BaseHash(res) == NameHash.Joaat(r.GetProperty("base").GetString()!), $"{off:x}: hash da base");
                baseOk++;
            }
        }
        Assert.True(maxAbs < 1.0, $"delta maximo {maxAbs} m");
        Assert.Equal(1879, lod0);
        Assert.Equal(lod0, baseOk);
    }
}

