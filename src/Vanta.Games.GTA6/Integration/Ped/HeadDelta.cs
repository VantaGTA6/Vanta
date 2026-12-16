using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/headdelta.rs (is_delta, decode, offsets). Ver NOTICE.md.
// Nao portado: `run` (casamento delta -> cabeca por malha, depende do leitor de malhas do SixNG) e a escrita de GLB.

/// <summary>
/// Delta de identidade de cabeca: recurso sem nome do packs.rpf que move cada vertice da cabeca-base
/// da classe (<c>head_&lt;classe&gt;_base_000_&lt;x&gt;_full</c>) para uma cabeca: <c>vertice = base + delta</c>.
/// </summary>
public static class HeadDelta
{
    /// <summary>Teste barato so na pagina de sistema (240 bytes, descritor 0x50000070, flags 0x1601).</summary>
    public static bool IsDelta(PedResource r) =>
        r.Sys.Length >= 0x90 && r.Sys.Length <= 0x200 && r.U64(0x10) == 0x50000070 && r.U32(0x80) == 0x1601 && r.U64(0x88) == 0x60000000 && r.U32(0x58) != 0;

    /// <summary>joaat da cabeca-base (LOD0; os deltas LOD1-3 carregam outros hashes).</summary>
    public static uint BaseHash(PedResource r) => r.U32(0x58);

    /// <summary>Vertices que o buffer comporta (pode incluir preenchimento).</summary>
    public static int Capacity(PedResource r) => r.Gfx.Length < 0x20 ? 0 : (r.Gfx.Length - 0x20) / 8;

    /// <summary>
    /// Decodifica os primeiros <paramref name="v"/> deltas (espaco RAGE, Z-up, metros): base em 0x04, passo em 0x10,
    /// depois V x u64 em 0x20 quantizados como as posicoes das malhas (x, y de 24 bits, z de 16).
    /// </summary>
    public static Vector3[] Decode(PedResource r, int v)
    {
        var g = r.Gfx;
        if (g.Length < 0x20) throw new InvalidOperationException("graphics buffer too short");
        float F(int o) => BitConverter.ToSingle(g, o);
        Vector3 b = new(F(4), F(8), F(12)), s = new(F(0x10), F(0x14), F(0x18));
        int n = Math.Min((g.Length - 0x20) / 8, v);
        if (n < v) throw new InvalidOperationException($"{n} deltas stored, {v} needed");
        var o = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            ulong q = BitConverter.ToUInt64(g, 0x20 + 8 * i);
            o[i] = new Vector3(
                (float)((((q >> 16) & 0xffff) << 8) | (q & 0xff)) * s.X + b.X,
                (float)((((q >> 32) & 0xffff) << 8) | ((q >> 8) & 0xff)) * s.Y + b.Y,
                (float)(q >> 48) * s.Z + b.Z);
        }
        return o;
    }

    /// <summary>Cabeca = base + delta, vertice a vertice.</summary>
    public static Vector3[] Apply(IReadOnlyList<Vector3> baseHead, IReadOnlyList<Vector3> delta)
    {
        if (delta.Count < baseHead.Count) throw new ArgumentException("fewer deltas than vertices");
        var o = new Vector3[baseHead.Count];
        for (int i = 0; i < o.Length; i++) o[i] = new Vector3(baseHead[i].X + delta[i].X, baseHead[i].Y + delta[i].Y, baseHead[i].Z + delta[i].Z);
        return o;
    }

    /// <summary>
    /// Deslocamento de cada vertice da base numa cabeca com a mesma topologia: casa por UV0 (1e-5) e, havendo varios,
    /// pelo mais proximo; descarta deslocamentos de 5 cm ou mais.
    /// </summary>
    public static Vector3?[] Offsets((IReadOnlyList<Vector3> P, IReadOnlyList<Vector2> Uv) baseMesh, (IReadOnlyList<Vector3> P, IReadOnlyList<Vector2> Uv) head)
    {
        static (long, long) Key(Vector2 u) => ((long)MathF.Round(u.X * 1e5f, MidpointRounding.AwayFromZero), (long)MathF.Round(u.Y * 1e5f, MidpointRounding.AwayFromZero));
        var byUv = new Dictionary<(long, long), List<int>>();
        for (int i = 0; i < head.Uv.Count; i++)
        {
            var k = Key(head.Uv[i]);
            if (!byUv.TryGetValue(k, out var l)) byUv[k] = l = new List<int>();
            l.Add(i);
        }
        static float D2(Vector3 a, Vector3 b) => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z);
        var o = new Vector3?[baseMesh.P.Count];
        for (int j = 0; j < o.Length; j++)
        {
            if (!byUv.TryGetValue(Key(baseMesh.Uv[j]), out var c)) continue;
            var p = baseMesh.P[j];
            int best = c[0];
            foreach (var i in c) if (D2(head.P[i], p) < D2(head.P[best], p)) best = i;
            var q = head.P[best];
            var d = new Vector3(q.X - p.X, q.Y - p.Y, q.Z - p.Z);
            if (MathF.Abs(d.X) < 0.05f && MathF.Abs(d.Y) < 0.05f && MathF.Abs(d.Z) < 0.05f) o[j] = d;
        }
        return o;
    }
}
