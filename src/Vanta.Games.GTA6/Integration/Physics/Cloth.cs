#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Vanta.Games.GTA6.Integration.Ped;

namespace Vanta.Games.GTA6.Integration.Physics;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/cloth.rs (Set, Edge, Cloth, is_cloth, read_set, parse, rest_matches, bbox,
// Volumes, BoxVolume, is_volumes, parse_volumes). Ver NOTICE.md.
// shortcut: so LEITOR. O SixNG decodifica pouco do formato (o resto da pagina de sistema nao e decodificado, o `w` da particula
// tem significado desconhecido) e o Vanta nao tem simulacao Verlet; nao ha animacao. O scan de nomes (hashes na pagina que
// resolvem para nomes de peca/osso, cloth.rs `names`) nao foi portado: depende do dicionario do SixNG e nao muda os numeros.

public sealed class ClothEdge
{
    public ushort A, B;
    public float Rest, K;
    public uint Flags;
}

public sealed class ClothSet
{
    /// <summary>x, y, z, w (espaco do modelo, Z para cima, metros).</summary>
    public List<float[]> Particles = new();
    public List<ClothEdge> Edges = new();

    /// <summary>Arestas cujo comprimento de repouso bate com a distancia das particulas na pose guardada (1 mm + 0,1 %).</summary>
    public int RestMatches() => Edges.Count(e =>
    {
        var p = Particles[e.A];
        var q = Particles[e.B];
        float d = MathF.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2]));
        return MathF.Abs(d - e.Rest) <= 1e-3f + 1e-3f * e.Rest;
    });
}

public sealed class ClothData
{
    public bool Soft;
    public List<ClothSet> Sets = new();

    public float[][] BBox()
    {
        var b = new[] { new[] { float.MaxValue, float.MaxValue, float.MaxValue }, new[] { float.MinValue, float.MinValue, float.MinValue } };
        foreach (var p in Sets.SelectMany(s => s.Particles))
            for (int a = 0; a < 3; a++) { b[0][a] = MathF.Min(b[0][a], p[a]); b[1][a] = MathF.Max(b[1][a], p[a]); }
        return b;
    }
}

public sealed class BoxVolume
{
    public float[] Centre = new float[3], Rotation = new float[4], Half = new float[3];
}

/// <summary>Volumes de caixa ao lado dos recursos de pano de um pack de mapa (byte 0x1A = 5 e a tag de soft body em 0x1C).</summary>
public sealed class Volumes
{
    public List<BoxVolume> Boxes = new();
    /// <summary>(hash da chave em hex, indices das caixas)</summary>
    public List<(string Key, List<ushort> Boxes)> Groups = new();
}

public static class ClothDecoder
{
    public const byte TypeCloth = 2, TypeVolumes = 5;
    public const uint SoftTag = 0x7d8f3db3;

    static bool Tag(byte[] sys, out uint tag)
    {
        tag = sys.Length >= 0x20 ? BitConverter.ToUInt32(sys, 0x1C) : 0;
        return sys.Length >= 0x48;
    }

    /// <summary>Teste barato so na pagina de sistema.</summary>
    public static bool IsCloth(byte[] sys) => Tag(sys, out var t) && sys[0x1A] == TypeCloth && (t == 0 || t == SoftTag);

    public static bool IsVolumes(byte[] sys) => Tag(sys, out var t) && sys[0x1A] == TypeVolumes && t == SoftTag;

    static ClothSet? ReadSet(PedResource r, int at, out string? error)
    {
        error = null;
        if (r.Sys.Length < at + 0x1C) return null;
        ulong pp = r.U64(at), ep = r.U64(at + 0x10);
        int n = r.U16(at + 8), m = r.U16(at + 0x18);
        if (n == 0) return null;
        int? po = r.SysOff(pp), eo = m == 0 ? 0 : r.SysOff(ep);
        if (po is null || eo is null) { error = "particle / edge pointer outside the system page"; return null; }
        if (po.Value + 16 * n > r.Sys.Length || eo.Value + 16 * m > r.Sys.Length) { error = "particle / edge array past the system page"; return null; }
        var set = new ClothSet();
        for (int i = 0; i < n; i++)
        {
            int o = po.Value + 16 * i;
            set.Particles.Add(new[] { r.F32(o), r.F32(o + 4), r.F32(o + 8), r.F32(o + 12) });
        }
        for (int i = 0; i < m; i++)
        {
            int o = eo.Value + 16 * i;
            set.Edges.Add(new ClothEdge { A = r.U16(o), B = r.U16(o + 2), Rest = r.F32(o + 4), K = r.F32(o + 8), Flags = r.U32(o + 12) });
        }
        if (set.Edges.Any(e => e.A >= n || e.B >= n)) { error = "edge index past the particle count"; return null; }
        if (set.Particles.Any(p => !p.Take(3).All(v => float.IsFinite(v) && MathF.Abs(v) < 1e4f))) { error = "particle position not finite"; return null; }
        return set;
    }

    /// <summary>Decodifica um pano / soft body da pagina de sistema; null com <paramref name="error"/> quando nao confere.</summary>
    public static ClothData? Parse(PedResource r, out string? error)
    {
        error = null;
        if (!IsCloth(r.Sys)) { error = "not a cloth resource"; return null; }
        var first = ReadSet(r, 0x28, out error);
        if (first == null) { error ??= "no particles"; return null; }
        var c = new ClothData { Soft = r.U32(0x1C) == SoftTag };
        c.Sets.Add(first);
        // segundo conjunto: opcional, ignorado se nao decodifica
        var second = ReadSet(r, 0x2C8, out _);
        if (second != null) c.Sets.Add(second);
        return c;
    }

    public static Volumes? ParseVolumes(PedResource r, out string? error)
    {
        error = null;
        if (!IsVolumes(r.Sys)) { error = "not a volume resource"; return null; }
        int n = (int)r.U32(0x28);
        if (r.SysOff(r.U64(0x30)) is not int arr) { error = "box array pointer outside the system page"; return null; }
        if (n == 0 || n > 4096 || arr + 0x90 * n > r.Sys.Length) { error = $"bad box count {n}"; return null; }
        float[] F3(int o) => new[] { r.F32(o), r.F32(o + 4), r.F32(o + 8) };
        var v = new Volumes();
        for (int i = 0; i < n; i++)
        {
            int e = arr + 0x90 * i;
            v.Boxes.Add(new BoxVolume { Centre = F3(e), Rotation = new[] { r.F32(e + 0x10), r.F32(e + 0x14), r.F32(e + 0x18), r.F32(e + 0x1C) }, Half = F3(e + 0x50) });
        }
        if (v.Boxes.Any(b => MathF.Abs(b.Rotation[0] * b.Rotation[0] + b.Rotation[1] * b.Rotation[1] + b.Rotation[2] * b.Rotation[2] + b.Rotation[3] * b.Rotation[3] - 1f) > 1e-2f || !b.Centre.Concat(b.Half).All(x => float.IsFinite(x) && MathF.Abs(x) < 1e4f)))
        { error = "box not a unit rotation / finite size"; return null; }
        if (r.SysOff(r.U64(0x40)) is int m)
        {
            int groups = (int)Math.Min(r.U32(0x3C), 1024u);
            for (int k = 0; k < groups; k++)
            {
                int e = m + 16 + 24 * k;
                if (e + 24 > r.Sys.Length) break;
                int cnt = (int)r.U32(e + 8);
                var idx = new List<ushort>();
                if (r.SysOff(r.U64(e + 16)) is int l && l + 2 * cnt <= r.Sys.Length && cnt <= n)
                    for (int j = 0; j < cnt; j++) idx.Add(r.U16(l + 2 * j));
                v.Groups.Add(($"{r.U32(e):x8}", idx));
            }
        }
        return v;
    }
}
