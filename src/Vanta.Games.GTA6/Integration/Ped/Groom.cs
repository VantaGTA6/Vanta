using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/groom.rs (parse, Style, Groom::coat/coat_with, width_at,
// stored_strands, roots_in_box, continuous, category). Ver Integration\Ped\NOTICE.md.
// Nao portado: Colliders e Shell (regras de exibicao, nao dados do jogo), as saidas glTF (ribbons/coat_glb/lines).

/// <summary>Registro de estilo de fio: deslocamentos 2D ao longo do fio (metade do par de half-floats + amostras).</summary>
public sealed class GroomStyle
{
    public float[] Lo = new float[2];
    public float[] Hi = new float[2];
    public List<uint> Samples = new();

    /// <summary>(x, y, z) em <paramref name="u"/> (0 raiz .. 1 ponta).</summary>
    public Vector3 At(float u)
    {
        int n = Samples.Count;
        if (n == 0) return new Vector3(0, 0, u);
        static float[] D(uint v) => new[] { (v & 1023) / 1023.0f, ((v >> 10) & 1023) / 1023.0f, (v >> 20) / 4095.0f };
        float x = Math.Clamp(u, 0f, 1f) * (n - 1);
        int i = Math.Min((int)x, Math.Max(n - 2, 0));
        var a = D(Samples[i]);
        var b = D(Samples[Math.Min(i + 1, n - 1)]);
        float f = Math.Clamp(x - i, 0f, 1f);
        float M(int q) => a[q] + (b[q] - a[q]) * f;
        return new Vector3(Lo[0] + (Hi[0] - Lo[0]) * M(0), Lo[1] + (Hi[1] - Lo[1]) * M(1), M(2));
    }

    /// <summary>Remodela um fio (pontos em ordem, raiz primeiro) com o estilo; <paramref name="k"/> e o peso por ponto.</summary>
    public void Apply(Vector3[] pts, Func<float, Vector3> up, bool swap, Func<Vector3, float> kStrength)
    {
        int k = pts.Length;
        if (k < 2 || Samples.Count == 0) return;
        var arc = new float[k];
        for (int j = 1; j < k; j++)
        {
            var e = V.Sub(pts[j], pts[j - 1]);
            arc[j] = arc[j - 1] + MathF.Sqrt(V.Dot(e, e));
        }
        float total = arc[k - 1];
        if (total <= 1e-6f) return;
        var src = (Vector3[])pts.Clone();
        for (int j = 0; j < k; j++)
        {
            var xyz = At(j / (float)(k - 1));
            float x = xyz.X, y = xyz.Y, z = xyz.Z;
            float s = Math.Clamp(z, 0f, 1f) * total;
            int i = 0; // partition_point(a <= s)
            while (i < k && arc[i] <= s) i++;
            i = Math.Clamp(i, 1, k - 1);
            float seg = MathF.Max(arc[i] - arc[i - 1], 1e-9f);
            float f = Math.Clamp((s - arc[i - 1]) / seg, 0f, 1f);
            var e = V.Sub(src[i], src[i - 1]);
            var bs = new Vector3(src[i - 1].X + e.X * f, src[i - 1].Y + e.Y * f, src[i - 1].Z + e.Z * f);
            float len = MathF.Sqrt(x * x + y * y);
            float ff = len > 1e-9f ? Math.Clamp((0.0008f + kStrength(bs) * (len - 0.0008f)) / len, 0f, 1f) : 0f;
            x *= ff; y *= ff;
            float l = MathF.Max(MathF.Sqrt(V.Dot(e, e)), 1e-9f);
            var t = new Vector3(e.X / l, e.Y / l, e.Z / l);
            var upv = up(Math.Clamp(z, 0f, 1f));
            float d = V.Dot(upv, t);
            var nn = new Vector3(upv.X - t.X * d, upv.Y - t.Y * d, upv.Z - t.Z * d);
            float nl = MathF.Sqrt(V.Dot(nn, nn));
            if (nl < 1e-6f) { pts[j] = bs; continue; }
            var n = new Vector3(nn.X / nl, nn.Y / nl, nn.Z / nl);
            var bv = new Vector3(n.Y * t.Z - n.Z * t.Y, n.Z * t.X - n.X * t.Z, n.X * t.Y - n.Y * t.X);
            float a = swap ? y : x, b = swap ? x : y;
            pts[j] = new Vector3(bs.X + n.X * a + bv.X * b, bs.Y + n.Y * a + bv.Y * b, bs.Z + n.Z * a + bv.Z * b);
        }
    }
}

/// <summary>Fios gerados entre as guias (<see cref="Groom.Coat"/>).</summary>
public sealed class GroomCoat
{
    public int K;
    public List<Vector3> Points = new();
    public List<(uint[] Tri, float[] W)> Guides = new();
    public List<Vector3> Normals = new();
    public List<byte> Variants = new();
    public List<uint> Clumps = new();
    public int Stored;
    public int Strands => Guides.Count;
}

/// <summary>Grooming de fios (cabelo, barba, sobrancelha, cilios) de um recurso packs.rpf.</summary>
public sealed class Groom
{
    public const byte TypeGroom = 3;
    public const uint GroomTag = 0x7d8f3db3;

    public int Strands, PointsPerStrand;
    public Vector3[] Points = Array.Empty<Vector3>();
    public float[] W = Array.Empty<float>();
    public List<uint[]> Roots = new();
    public float[] Lengths = Array.Empty<float>();
    public float[][] RootUv = Array.Empty<float[]>();
    public uint[] Bones = Array.Empty<uint>();
    public Vector3[] RootBox = new Vector3[2];
    public Vector3[]? GroupBox;
    public List<byte[]> TriCounts = new();
    public float Width;
    public byte[] Taper = new byte[16];
    public float TintWeight = 1f;
    public List<byte[]> PickSteps = new();
    public uint Seed;
    public float[] LengthVar = new float[2];
    public byte[] Head = Array.Empty<byte>();
    public List<byte[]> Corners = new();
    public float[] ClumpScale = { 1f, 1f };
    public List<GroomStyle> Styles = new();
    public byte ClumpType;
    public List<uint> GuideTri = new();
    public List<byte[]> Twist = new();

    // ---- leitura -------------------------------------------------------------------------------

    public static bool IsGroom(byte[] sys) =>
        sys.Length >= 0xE0 && sys[0x1A] == TypeGroom && BitConverter.ToUInt32(sys, 0x1C) == GroomTag;

    public static float F16(ushort h)
    {
        float s = (h & 0x8000) != 0 ? -1f : 1f;
        int e = (h >> 10) & 0x1F;
        float m = h & 0x3FF;
        return s * e switch
        {
            0 => m / 1024f * MathF.Pow(2f, -14),
            31 => float.PositiveInfinity,
            _ => (1f + m / 1024f) * MathF.Pow(2f, e - 15),
        };
    }

    /// <summary>Decodifica um groom a partir dos segmentos virtual (sys) e fisico (gfx) do recurso.</summary>
    public static Groom Parse(byte[] sys, byte[] gfx)
    {
        if (!IsGroom(sys)) throw new InvalidOperationException("not a groom resource");
        ushort S16(int o) => o >= 0 && o + 2 <= sys.Length ? BitConverter.ToUInt16(sys, o) : (ushort)0;
        uint S32(int o) => o >= 0 && o + 4 <= sys.Length ? BitConverter.ToUInt32(sys, o) : 0u;
        ulong S64(int o) => o >= 0 && o + 8 <= sys.Length ? BitConverter.ToUInt64(sys, o) : 0ul;
        float Sf(int o) => BitConverter.UInt32BitsToSingle(S32(o));
        int? SysOff(ulong p) { if (p >> 28 == 5) { var o = (int)(p & 0x0FFFFFFF); if (o < sys.Length) return o; } return null; }
        int? GfxOff(ulong p) { if (p >> 28 == 6) { var o = (int)(p & 0x0FFFFFFF); if (o <= gfx.Length) return o; } return null; }
        Vector3 V3(int o) => new(Sf(o), Sf(o + 4), Sf(o + 8));

        int desc = SysOff(S64(0x70)) ?? throw new InvalidOperationException("no buffer descriptor");
        int bas = GfxOff(S64(desc + 0x18)) ?? throw new InvalidOperationException("no graphics buffer");
        var g = new ArraySegment<byte>(gfx, bas, gfx.Length - bas);
        ushort G16(int o) => o >= 0 && o + 2 <= g.Count ? BitConverter.ToUInt16(gfx, bas + o) : (ushort)0;
        uint G32(int o) => o >= 0 && o + 4 <= g.Count ? BitConverter.ToUInt32(gfx, bas + o) : 0u;

        int s = G16(0x58), t = G16(0x5A), k = (int)G32(0x5C);
        if (s == 0 || k == 0 || k > 1024) throw new InvalidOperationException($"unexpected groom header (S {s}, K {k})");
        int B(int i) => (int)G32(0x30 + 4 * i);
        int b0 = B(0), b4 = B(4), b5 = B(5);
        if (b5 < 0 || b5 + s * k * 8 > g.Count) throw new InvalidOperationException("point section outside the buffer");

        var r = new Groom { Strands = s, PointsPerStrand = k };
        r.Points = new Vector3[s * k];
        r.W = new float[s * k];
        for (int i = 0; i < s * k; i++)
        {
            int o = b5 + i * 8;
            r.Points[i] = new Vector3(F16(G16(o)), F16(G16(o + 2)), F16(G16(o + 4)));
            r.W[i] = F16(G16(o + 6));
        }
        if (t > 0 && b4 > 0)
        {
            if (b4 + t * 6 > g.Count) throw new InvalidOperationException("root triangles outside the buffer");
            int b6 = B(6);
            bool counts = b6 > 0 && b6 + t * 4 <= g.Count;
            for (int n = 0; n < t; n++)
            {
                uint a = G16(b4 + n * 6), b = G16(b4 + n * 6 + 2), c = G16(b4 + n * 6 + 4);
                if (a < s && b < s && c < s)
                {
                    r.Roots.Add(new[] { a, b, c });
                    if (counts) r.TriCounts.Add(new[] { gfx[bas + b6 + 4 * n], gfx[bas + b6 + 4 * n + 1], gfx[bas + b6 + 4 * n + 2], gfx[bas + b6 + 4 * n + 3] });
                }
            }
        }
        int a2 = (int)G32(0x08);
        if (a2 > 0 && a2 + s * 4 <= g.Count)
        {
            r.RootUv = new float[s][];
            for (int i = 0; i < s; i++) r.RootUv[i] = new[] { F16(G16(a2 + i * 4)), F16(G16(a2 + i * 4 + 2)) };
        }
        if (b0 > 0 && b0 + s * 2 <= g.Count)
        {
            r.Lengths = new float[s];
            for (int i = 0; i < s; i++) r.Lengths[i] = F16(G16(b0 + i * 2));
        }
        int nb = (int)S32(0x98);
        if (SysOff(S64(0xA0)) is int bo && nb <= 4096)
        {
            r.Bones = new uint[nb];
            for (int i = 0; i < nb; i++) r.Bones[i] = S32(bo + 4 * i);
        }
        r.RootBox = new[] { V3(0x30), V3(0x40) };
        var gb = new[] { V3(0x50), V3(0x60) };
        if (gb[0].X <= gb[1].X && float.IsFinite(gb[0].X) && float.IsFinite(gb[1].X) && MathF.Abs(gb[0].X) < 1e30f) r.GroupBox = gb;
        float w = F16(S16(0xF0));
        r.Width = float.IsFinite(w) && w > 0 && w < 0.01f ? w : 0f;
        r.Taper = sys.Length >= 0x120 ? sys[0x110..0x120] : Enumerable.Repeat((byte)255, 16).ToArray();

        // estilos de fio: registros de 8 + 4N bytes de +0x20 ate a proxima secao
        int st = (int)G32(0x20);
        if (st > 0)
        {
            int end = Enumerable.Range(0, 0x50 / 4).Select(i => (int)G32(i * 4)).Where(o => o > st).DefaultIfEmpty(g.Count).Min();
            end = Math.Min(end, g.Count);
            int o = st;
            while (o + 12 <= end && r.Styles.Count < 4)
            {
                var lo = new[] { F16(G16(o)), F16(G16(o + 2)) };
                var hi = new[] { F16(G16(o + 4)), F16(G16(o + 6)) };
                var samples = new List<uint>();
                int q = o + 8;
                while (q + 4 <= end)
                {
                    uint v = G32(q);
                    if (samples.Count > 0 && (v >> 20) < (samples[^1] >> 20)) break;
                    samples.Add(v);
                    q += 4;
                }
                if (!lo.Concat(hi).All(float.IsFinite) || samples.Count < 2) break;
                if (r.Styles.Count > 0 && r.Styles[0].Samples.Count != samples.Count) break;
                r.Styles.Add(new GroomStyle { Lo = lo, Hi = hi, Samples = samples });
                o = q;
            }
        }
        List<byte[]> Quads(int off) => off > 0 && off + s * 4 <= g.Count
            ? Enumerable.Range(0, s).Select(i => new[] { gfx[bas + off + 4 * i], gfx[bas + off + 4 * i + 1], gfx[bas + off + 4 * i + 2], gfx[bas + off + 4 * i + 3] }).ToList()
            : new List<byte[]>();
        r.Corners = Quads((int)G32(0x00));
        int a1 = (int)G32(0x04);
        if (a1 > 0 && a1 + s * 4 <= g.Count)
            for (int i = 0; i < s; i++) r.GuideTri.Add(G16(a1 + 4 * i));
        r.PickSteps = Quads((int)G32(0x0C));
        r.Twist = Quads((int)G32(0x24));
        r.TintWeight = sys.Length > 0x12C ? sys[0x12C] / 255f : 1f;
        r.Seed = G32(0x7C);
        r.LengthVar = new[] { F16(G16(0x60)), F16(G16(0x62)) };
        r.Head = g.Count >= 0xC0 ? gfx[bas..(bas + 0xC0)] : Array.Empty<byte>();
        r.ClumpScale = new[] { sys.Length > 0x12A ? sys[0x12A] / 255f : 1f, sys.Length > 0x12B ? sys[0x12B] / 255f : 1f };
        r.ClumpType = sys.Length > 0x12D ? sys[0x12D] : (byte)0;
        return r;
    }

    // ---- derivados -----------------------------------------------------------------------------

    /// <summary>Fios que o groom guarda para a peca: soma de c0 + c1 sobre os triangulos de raiz (0 sem B6).</summary>
    public int StoredStrands => TriCounts.Sum(c => c[0] + c[1]);

    /// <summary>Largura (m) do fio no ponto j de k: largura guardada (0,3 mm sem) vezes o taper de 16 passos.</summary>
    public float WidthAt(int j, int k)
    {
        float bas = Width > 0 ? Width : 0.0003f;
        if (Taper.All(b => b == 0)) return bas;
        float f = j / (float)(Math.Max(k, 2) - 1);
        return bas * Taper[Math.Min((int)(f * 15f), 15)] / 255f;
    }

    /// <summary>Parcela das raizes dentro da caixa de raiz guardada.</summary>
    public float RootsInBox()
    {
        int k = PointsPerStrand, n = 0;
        const float eps = 1e-3f;
        for (int s = 0; s < Strands; s++)
        {
            var p = Points[s * k];
            if (p.X >= RootBox[0].X - eps && p.X <= RootBox[1].X + eps &&
                p.Y >= RootBox[0].Y - eps && p.Y <= RootBox[1].Y + eps &&
                p.Z >= RootBox[0].Z - eps && p.Z <= RootBox[1].Z + eps) n++;
        }
        return n / (float)Math.Max(Strands, 1);
    }

    /// <summary>Regiao do corpo pelos nomes de osso (palpite, como no SixNG).</summary>
    public static string Category(IReadOnlyList<string> bones, Vector3[] rootBox)
    {
        var c = CategoryByBones(bones);
        return c == "scalp" && rootBox[1].Z < 0.74f && rootBox[1].Y < 0f ? "face" : c;
    }

    static string CategoryByBones(IReadOnlyList<string> bones)
    {
        bool Has(Func<string, bool> f) => bones.Any(f);
        if (Has(b => b.StartsWith("SKEL_Tail") || b.StartsWith("MH_Tail") || b.Contains("_Fin") || b.Contains("Paw") || b.Contains("Wing"))) return "animal";
        if (Has(b => b.Contains("Brow") || b.Contains("Lid") || b.Contains("Lash"))) return "brows / lashes";
        if (Has(b => b.Contains("Ear") || b.Contains("Cheek") || b.Contains("Throat") || b.Contains("Chin") || b.Contains("Jaw") || b.Contains("Lip"))) return "face";
        if (Has(b => b == "BM_Head" || b == "SKEL_Head" || b == "SKEL_HEAD" || b.Contains("Occipitalis"))) return "scalp";
        if (Has(b => b.Contains("Pectoralis") || b.Contains("Scapula") || b.Contains("Spine") || b.Contains("Pelvis") || b.Contains("Thigh") || b.Contains("Arm"))) return "body";
        return "other";
    }

    // ---- crescimento dos fios (coat) ------------------------------------------------------------

    /// <summary>
    /// Os fios que o jogo cresce a partir das guias, pela aritmetica do seu programa (<see cref="HairGen"/>):
    /// fios espalhados (c0 por triangulo) e fios em clumps (c1 por triangulo, em c2 clumps; modo 16 por guia).
    /// <paramref name="share"/> de cada populacao. Vazio sem B6. Estilo (+0x24) sem colliders: peso = forca 1.
    /// </summary>
    public GroomCoat Coat(float share)
    {
        int k = PointsPerStrand;
        var c = new GroomCoat { K = k, Stored = StoredStrands };
        share = Math.Clamp(share, 0f, 1f);
        if (share <= 0f || k == 0 || TriCounts.Count != Roots.Count || Roots.Count == 0) return c;

        Vector3 Normal(uint[] t)
        {
            var g = t.Select(x => (int)x * k).ToArray();
            return V.Unit(V.Cross(V.Sub(Points[g[1]], Points[g[0]]), V.Sub(Points[g[2]], Points[g[0]])), new Vector3(0, 0, 1));
        }
        Vector3 Blend(uint[] t, float[] w, int j)
        {
            var g = t.Select(x => (int)x * k).ToArray();
            Vector3 a = Points[g[0] + j], b = Points[g[1] + j], d = Points[g[2] + j];
            return new Vector3(a.X * w[0] + b.X * w[1] + d.X * w[2], a.Y * w[0] + b.Y * w[1] + d.Y * w[2], a.Z * w[0] + b.Z * w[1] + d.Z * w[2]);
        }
        float Mix(uint[] t, float[] w, Func<int, float> f) => f((int)t[0]) * w[0] + f((int)t[1]) * w[1] + f((int)t[2]) * w[2];
        float Len(uint[] t, float[] w, float d) =>
            Lengths.Length == Strands ? HairGen.Length(Mix(t, w, s => Lengths[s]), d, LengthVar) : float.MaxValue;
        float[] Steps(uint[] t, float[] w)
        {
            var def = new float[] { 64, 128, 191 };
            return new[] { 0, 1, 2 }.Select(q => Mix(t, w, s => s < PickSteps.Count ? PickSteps[s][q] : def[q]) / 255f).ToArray();
        }

        // estilo: ligado onde a peca guarda os angulos de quadro (+0x24), forca 1 (padrao do jogo)
        const float strength = 1f;
        bool off = Twist.Count != Strands;
        Func<Vector3, float> weight = _ => strength;
        void Style(Vector3[] pts, Vector3 nr, float d, (int G, float W)[] guides)
        {
            if (off || Styles.Count == 0) return;
            int i = Math.Min((int)(d * Styles.Count), Styles.Count - 1);
            var knots = new float[4];
            for (int q = 0; q < 4; q++)
                knots[q] = guides.Sum(gw => gw.W * (Twist[gw.G][q] * (MathF.Tau / 255f) - MathF.PI));
            var e1 = V.Unit(V.Cross(nr, MathF.Abs(nr.Z) < 0.9f ? new Vector3(0, 0, 1) : new Vector3(1, 0, 0)), new Vector3(1, 0, 0));
            var e2 = V.Cross(nr, e1);
            float phi = Fract(d * 7919f) * MathF.Tau;
            var r0 = new Vector3(e1.X * MathF.Cos(phi) + e2.X * MathF.Sin(phi), e1.Y * MathF.Cos(phi) + e2.Y * MathF.Sin(phi), e1.Z * MathF.Cos(phi) + e2.Z * MathF.Sin(phi));
            int n = pts.Length;
            var tangents = new Vector3[n];
            for (int j = 0; j < n; j++) tangents[j] = V.Unit(V.Sub(pts[Math.Min(j + 1, n - 1)], pts[Math.Max(j - 1, 0)]), nr);
            Vector3 Axis(float z)
            {
                float x = z * 3f;
                int s = Math.Min((int)x, 2);
                float th = knots[s] + (knots[s + 1] - knots[s]) * (x - s);
                var tt = tangents[Math.Min((int)MathF.Round(z * (tangents.Length - 1), MidpointRounding.AwayFromZero), tangents.Length - 1)];
                var nn = V.Unit(V.Sub(r0, V.Scale(tt, V.Dot(r0, tt))), nr);
                var bb = V.Cross(tt, nn);
                return new Vector3(nn.X * MathF.Cos(th) + bb.X * MathF.Sin(th), nn.Y * MathF.Cos(th) + bb.Y * MathF.Sin(th), nn.Z * MathF.Cos(th) + bb.Z * MathF.Sin(th));
            }
            Styles[i].Apply(pts, Axis, false, weight);
        }
        static float Fract(float x) => x - MathF.Truncate(x);

        void Add(Vector3[] pts) { c.Points.AddRange(pts); }

        // fios espalhados
        var density = TriCounts.Select(q => q[0]).ToArray();
        int top = density.Length == 0 ? 0 : density.Max();
        int nScat = (int)MathF.Round(density.Sum(d => (float)d) * share, MidpointRounding.AwayFromZero);
        if (top > 0)
        {
            for (uint i = 0; i < nScat; i++)
            {
                var (ti, v20) = HairGen.Pick(i, density, 1f / top);
                var t = Roots[ti];
                var (seed, w) = HairGen.SeedBary((uint)ti, Seed, v20);
                var draws = new HairGen.Draws(seed);
                float dLen = draws.Next(); draws.Next(); float dVar = draws.Next();
                var pts = HairGen.Grow(k, Len(t, w, dLen), j => Blend(t, w, j));
                var nr = Normal(t);
                Style(pts, nr, dVar, new[] { ((int)t[0], w[0]), ((int)t[1], w[1]), ((int)t[2], w[2]) });
                Add(pts);
                c.Normals.Add(nr);
                c.Guides.Add((t, w));
                c.Variants.Add(HairGen.Variant(dVar, Steps(t, w)));
                c.Clumps.Add(0);
            }
        }

        // fios em clumps
        var profile = Head.Length >= 0xA0 ? Enumerable.Range(0, 16).Select(i => Head[0x90 + i] / 255f).ToArray() : Enumerable.Repeat(1f, 16).ToArray();
        float Pull(float f)
        {
            float x = Math.Clamp(f, 0f, 1f) * 15f;
            int i = Math.Min((int)x, 14);
            return profile[i] + (profile[i + 1] - profile[i]) * (x - i);
        }
        void Walk(Vector3[] centre, Vector3 fa, Vector3 fb, float radius, float tx, float ty, float len, Vector3 nr)
        {
            float total = 0;
            for (int i = 0; i + 1 < centre.Length; i++) { var e = V.Sub(centre[i + 1], centre[i]); total += MathF.Sqrt(V.Dot(e, e)); }
            total = MathF.Max(total, 1e-9f);
            Vector3 Off(float f)
            {
                float r = (1f - Pull(f)) * radius;
                return new Vector3(r * (tx * fa.X + ty * fb.X), r * (tx * fa.Y + ty * fb.Y), r * (tx * fa.Z + ty * fb.Z));
            }
            var o = Off(0f);
            var p = new Vector3(centre[0].X + o.X, centre[0].Y + o.Y, centre[0].Z + o.Z);
            Add(new[] { p });
            float arc = 0f, used = 0f;
            for (int j = 1; j < centre.Length; j++)
            {
                var e = V.Sub(centre[j], centre[j - 1]);
                float seg = MathF.Sqrt(V.Dot(e, e));
                arc += seg;
                var oo = Off(arc / total);
                var target = new Vector3(centre[j].X + oo.X, centre[j].Y + oo.Y, centre[j].Z + oo.Z);
                float step = MathF.Min(seg, MathF.Max(len - used, 0f));
                step = step > 0.0009765625f ? step : 0f;
                used += step;
                var dir = V.Unit(V.Sub(target, p), V.Unit(e, nr));
                p = new Vector3(p.X + dir.X * step, p.Y + dir.Y * step, p.Z + dir.Z * step);
                Add(new[] { p });
            }
        }
        uint clumpSeed = (Head.Length >= 0x84 ? BitConverter.ToUInt32(Head, 0x80) : 0u) ^ Seed;
        bool mode16 = ClumpType == 1 && GuideTri.Count == Strands && Corners.Count == Strands && Strands > 0;
        if (mode16)
        {
            uint total = (uint)TriCounts.Sum(q => (long)q[1]);
            uint n16 = (uint)MathF.Round(total * share, MidpointRounding.AwayFromZero);
            for (uint m = 0; m < n16; m++)
            {
                var draws = new HairGen.Draws(unchecked(clumpSeed ^ (m * 0x9e3779b9u + 0x7f4a7c15u)));
                int idx = Math.Min((int)(draws.Next() * Strands), Strands - 1);
                if (GuideTri[idx] >= Roots.Count) continue;
                var t = Roots[(int)GuideTri[idx]];
                var nr = Normal(t);
                var centre = Points.AsSpan(idx * k, k).ToArray();
                var head = V.Sub(centre[Math.Min(1, k - 1)], centre[0]);
                Vector3 InPlane(Vector3 a) => V.Sub(a, V.Scale(nr, V.Dot(a, nr)));
                Vector3? uAxis = null;
                if (RootUv.Length == Strands)
                {
                    Vector3 p0 = Points[(int)t[0] * k], p1 = Points[(int)t[1] * k], p2 = Points[(int)t[2] * k];
                    float[] u0 = RootUv[t[0]], u1 = RootUv[t[1]], u2 = RootUv[t[2]];
                    var e1 = V.Sub(p1, p0); var e2 = V.Sub(p2, p0);
                    float du1 = u1[0] - u0[0], dv1 = u1[1] - u0[1], du2 = u2[0] - u0[0], dv2 = u2[1] - u0[1];
                    float det = du1 * dv2 - du2 * dv1;
                    if (MathF.Abs(det) > 1e-12f) uAxis = InPlane(V.Scale(V.Sub(V.Scale(e1, dv2), V.Scale(e2, dv1)), 1f / det));
                }
                var fa = V.Unit(uAxis ?? InPlane(head), V.Unit(InPlane(head), new Vector3(1, 0, 0)));
                var fb = V.Unit(V.Cross(fa, nr), new Vector3(0, 1, 0));
                float radius = 0.001f * Corners[idx][1];
                float tx = (draws.Next() * 2f - 1f) * ClumpScale[0], ty = (draws.Next() * 2f - 1f) * ClumpScale[1];
                float dLen = draws.Next(), dVar = draws.Next();
                float len = Lengths.Length == Strands ? HairGen.Length(Lengths[idx], dLen, LengthVar) : float.MaxValue;
                int at = c.Points.Count;
                Walk(centre, fa, fb, radius, tx, ty, len, nr);
                var seg = c.Points.GetRange(at, k).ToArray();
                Style(seg, nr, dVar, new[] { (idx, 1f) });
                for (int q = 0; q < k; q++) c.Points[at + q] = seg[q];
                int pos = Array.IndexOf(t, (uint)idx);
                float[] w = pos switch { 0 => new[] { 1f, 0f, 0f }, 1 => new[] { 0f, 1f, 0f }, >= 2 => new[] { 0f, 0f, 1f }, _ => new[] { 1f / 3f, 1f / 3f, 1f / 3f } };
                c.Normals.Add(nr);
                c.Guides.Add((t, w));
                c.Variants.Add(HairGen.Variant(dVar, Steps(t, w)));
                c.Clumps.Add((uint)idx + 1);
            }
            return c;
        }
        float acc = 0f;
        uint clumpId = 0;
        for (int ti = 0; ti < Roots.Count; ti++)
        {
            var t = Roots[ti];
            var q = TriCounts[ti];
            uint members = q[1], clumps = Math.Max((uint)q[2], 1u);
            if (members == 0) continue;
            var nr = Normal(t);
            for (uint ck = 0; ck < clumps; ck++)
            {
                clumpId++;
                var (cseed, b) = HairGen.SeedBary((uint)ti, clumpSeed, unchecked(ck * 0x9e3779b9u) ^ 0x5bd1e995u);
                float radius = 0.001f * Mix(t, b, s => s < Corners.Count ? Corners[s][1] : 0f);
                var centre = Enumerable.Range(0, k).Select(j => Blend(t, b, j)).ToArray();
                var head = V.Sub(centre[Math.Min(1, k - 1)], centre[0]);
                var g0 = Points[(int)t[0] * k];
                var fa = V.Unit(V.Sub(head, V.Scale(nr, V.Dot(head, nr))), V.Unit(V.Sub(Points[(int)t[1] * k], g0), new Vector3(1, 0, 0)));
                var fb = V.Unit(V.Cross(fa, nr), new Vector3(0, 1, 0));
                uint m = members / clumps + (ck < members % clumps ? 1u : 0u);
                for (uint mi = 0; mi < m; mi++)
                {
                    acc += share;
                    if (acc < 1f) continue;
                    acc -= 1f;
                    var draws = new HairGen.Draws(unchecked(cseed + mi * 0x2545f491u));
                    float tx = (draws.Next() * 2f - 1f) * ClumpScale[0], ty = (draws.Next() * 2f - 1f) * ClumpScale[1];
                    float dLen = draws.Next(), dVar = draws.Next();
                    float len = Len(t, b, dLen);
                    int at = c.Points.Count;
                    Walk(centre, fa, fb, radius, tx, ty, len, nr);
                    var seg = c.Points.GetRange(at, k).ToArray();
                    Style(seg, nr, dVar, new[] { ((int)t[0], b[0]), ((int)t[1], b[1]), ((int)t[2], b[2]) });
                    for (int z = 0; z < k; z++) c.Points[at + z] = seg[z];
                    c.Normals.Add(nr);
                    c.Guides.Add((t, b));
                    c.Variants.Add(HairGen.Variant(dVar, Steps(t, b)));
                    c.Clumps.Add(clumpId);
                }
            }
        }
        return c;
    }
}

/// <summary>Aritmetica de vetor com a mesma ordem de operacoes do SixNG (sem SIMD).</summary>
static class V
{
    public static Vector3 Sub(Vector3 a, Vector3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static float Dot(Vector3 a, Vector3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public static Vector3 Cross(Vector3 a, Vector3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
    public static Vector3 Scale(Vector3 a, float f) => new(a.X * f, a.Y * f, a.Z * f);
    public static Vector3 Unit(Vector3 a, Vector3 or)
    {
        float l = MathF.Sqrt(Dot(a, a));
        return l > 1e-12f ? Scale(a, 1f / l) : or;
    }
}


