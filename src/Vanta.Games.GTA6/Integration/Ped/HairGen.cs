using System;
using System.Numerics;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/hairgen.rs. Ver Integration\Ped\NOTICE.md.

/// <summary>
/// Aritmetica do programa de geracao de fios do jogo (smh_gen_1): escolha do triangulo de raiz,
/// semente, pesos baricentricos, sorteios, comprimento e crescimento do fio.
/// </summary>
public static class HairGen
{
    /// <summary>Triangulo de raiz do fio <paramref name="strand"/> e o valor v20 que semeia o resto.</summary>
    public static (int Tri, uint V20) Pick(uint strand, byte[] density, float scale)
    {
        uint t = (uint)Math.Max(density.Length, 1);
        uint v3 = unchecked(0xef3efb11u + strand * 1664525u);
        uint tri = 0, v20 = 0;
        for (uint i = 0; i < 4; i++)
        {
            uint s0 = unchecked(i * 1664525u + 0x86945bedu);
            uint v11 = unchecked(s0 * 0x153e39ceu + v3);
            uint v5 = unchecked(0x31cd17d1u * v11 + 0x153e39ceu);
            uint v6 = unchecked(v5 * v11 + 0x31cd17d1u);
            uint v7 = unchecked(v6 * v5 + s0);
            v5 ^= v5 >> 16;
            v6 ^= v6 >> 16;
            v7 ^= v7 >> 16;
            uint v8 = unchecked(v7 * v5 + ((v11 >> 16) ^ v11));
            tri = (v8 >> 16) % t;
            uint v10 = unchecked(v8 * v6 + v5);
            uint a = unchecked(v10 * v8 + v6);
            uint b = unchecked(a * v10 + v7);
            v20 = a >> 8;
            float r = (b & 0xffffff) * (1.0f / 16777216.0f);
            float d = tri < density.Length ? density[tri] : 0;
            float p = Math.Clamp(d * scale, 0f, 1f);
            if (r < p) break;
        }
        return ((int)tri, v20);
    }

    static uint Mad(uint x, uint c) => unchecked(0x00c083c5u * (x & 0xffffff) + c);

    /// <summary>Semente do fio e pesos baricentricos da raiz sobre as tres guias do triangulo.</summary>
    public static (uint Seed, float[] W) SeedBary(uint tri, uint groomSeed, uint v20)
    {
        uint seed = unchecked(tri * 961u + groomSeed * 566029u + v20 * 31u);
        uint x1 = Mad(seed, 0x3c6ef35fu);
        uint x2 = Mad(x1, 0x3c6ef35fu);
        uint x3 = Mad(x2, x1);
        uint x4 = Mad(x3, x2);
        uint y1 = x3 ^ (x3 >> 12), y2 = x4 ^ (x4 >> 12);
        uint x5 = Mad(y2, y1);
        uint x6 = Mad(x5, y2);
        static float F(uint x) => ((x & 0xffffff) ^ (x >> 12)) * (1.0f / 16777216.0f);
        float r1 = F(x5), r2 = F(x6);
        float s = MathF.Sqrt(r1);
        return (seed, new[] { 1.0f - s, (1.0f - r2) * s, r2 * s });
    }

    /// <summary>Sorteios seguintes do fio, na ordem do programa: fator de comprimento, segundo sorteio, sorteio da variante.</summary>
    public sealed class Draws
    {
        public uint State;
        public Draws(uint seed) { State = seed; }

        public float Next()
        {
            State = unchecked(State * 747796405u + 2891336453u);
            uint st = State;
            uint w = unchecked(((st >> (int)((st >> 28) + 4)) ^ st) * 277803737u);
            return (((w >> 22) ^ w) & 0xffffff) * (1.0f / 16777216.0f);
        }
    }

    /// <summary>Variante de 2 bits: quantos dos tres limiares o sorteio nao fica abaixo.</summary>
    public static byte Variant(float draw, float[] steps)
    {
        byte n = 0;
        foreach (var s in steps) if (!(draw < s)) n++;
        return n;
    }

    /// <summary>Comprimento do fio: mistura dos comprimentos das guias, variada pelo sorteio. <paramref name="v"/> = (quantidade, fator minimo).</summary>
    public static float Length(float blend, float draw, float[] v)
    {
        float k = v[1] + draw * (1.0f - v[1]);
        return blend + (blend * k - blend) * v[0];
    }

    /// <summary>Pontos de um fio gerado: segue a mistura das guias e para em <paramref name="len"/>.</summary>
    public static Vector3[] Grow(int k, float len, Func<int, Vector3> blend)
    {
        const float Eps = 1.1920929e-7f;
        const float Tiny = 0.0009765625f;
        var o = new Vector3[k];
        if (k == 0) return o;
        var p = blend(0);
        o[0] = p;
        float used = 0f;
        for (int j = 1; j < k; j++)
        {
            var q = blend(j);
            var e = new Vector3(q.X - p.X, q.Y - p.Y, q.Z - p.Z);
            float le = MathF.Max(MathF.Sqrt(e.X * e.X + e.Y * e.Y + e.Z * e.Z), Eps);
            float step = MathF.Min(le, MathF.Max(len - used, 0f));
            step = step > Tiny ? step : 0f;
            used += step;
            float f = step / le;
            p = new Vector3(p.X + e.X * f, p.Y + e.Y * f, p.Z + e.Z * f);
            o[j] = p;
        }
        return o;
    }
}
