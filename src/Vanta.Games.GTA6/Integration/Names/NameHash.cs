using System;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Names;

// Port de SixNG (GPL-3.0), commit 9a248114:
//   crates/sixng-core/src/meta7a.rs  -> joaat, asset_id (MurmurHash3 x64-128, seed 0)
//   crates/sixng-core/src/names.rs   -> joaat_exact
// Ver Integration\Names\NOTICE.md.

/// <summary>Hashes de nome do GTA VI: joaat de 32 bits (shader, parametro, campo meta) e Murmur3 de 64 bits (id de arquivo do TOC).</summary>
public static class NameHash
{
    /// <summary>joaat do nome em minusculas (ASCII).</summary>
    public static uint Joaat(string s)
    {
        uint h = 0;
        foreach (char ch in s)
        {
            h = Step(h, ToLower(ch));
        }
        return Finish(h);
    }

    /// <summary>joaat sem passar para minusculas (nomes de campo meta com maiusculas).</summary>
    public static uint JoaatExact(string s)
    {
        uint h = 0;
        foreach (char ch in s)
        {
            h = Step(h, (byte)ch);
        }
        return Finish(h);
    }

    static byte ToLower(char c) => (byte)(c >= 'A' && c <= 'Z' ? c + 32 : c);

    static uint Step(uint h, byte c)
    {
        h += c;
        h += h << 10;
        h ^= h >> 6;
        return h;
    }

    static uint Finish(uint h)
    {
        h += h << 3;
        h ^= h >> 11;
        h += h << 15;
        return h;
    }

    /// <summary>
    /// Id de 64 bits de um arquivo/modelo: metade baixa de MurmurHash3 x64-128 (seed 0) do nome em minusculas.
    /// E o valor da coluna 73bcb72dce74f11f do TOC.
    /// </summary>
    public static ulong AssetId(string name) => Murmur3X64_128(Encoding.ASCII.GetBytes(name.ToLowerInvariant()), out _);

    /// <summary>MurmurHash3 x64-128, seed 0. Devolve a metade baixa (h1) e, em <paramref name="high"/>, a alta (h2).</summary>
    public static ulong Murmur3X64_128(ReadOnlySpan<byte> key, out ulong high)
    {
        const ulong C1 = 0x87c37b91114253d5UL;
        const ulong C2 = 0x4cf5ad432745937fUL;
        ulong h1 = 0, h2 = 0;
        int nblocks = key.Length / 16;
        for (int i = 0; i < nblocks; i++)
        {
            ulong k1 = BitConverter.ToUInt64(key.Slice(i * 16, 8));
            ulong k2 = BitConverter.ToUInt64(key.Slice(i * 16 + 8, 8));
            h1 ^= RotL(k1 * C1, 31) * C2;
            h1 = (RotL(h1, 27) + h2) * 5 + 0x52dce729;
            h2 ^= RotL(k2 * C2, 33) * C1;
            h2 = (RotL(h2, 31) + h1) * 5 + 0x38495ab5;
        }
        var tail = key.Slice(nblocks * 16);
        if (tail.Length > 8)
        {
            h2 ^= RotL(Word(tail.Slice(8)) * C2, 33) * C1;
        }
        if (tail.Length > 0)
        {
            h1 ^= RotL(Word(tail.Slice(0, Math.Min(8, tail.Length))) * C1, 31) * C2;
        }
        h1 ^= (ulong)key.Length;
        h2 ^= (ulong)key.Length;
        h1 += h2;
        h2 += h1;
        h1 = FMix(h1);
        h2 = FMix(h2);
        h1 += h2;
        h2 += h1;
        high = h2;
        return h1;
    }

    static ulong RotL(ulong x, int r) => (x << r) | (x >> (64 - r));

    static ulong Word(ReadOnlySpan<byte> b)
    {
        ulong v = 0;
        for (int i = 0; i < b.Length; i++)
        {
            v |= (ulong)b[i] << (8 * i);
        }
        return v;
    }

    static ulong FMix(ulong k)
    {
        k ^= k >> 33;
        k *= 0xff51afd7ed558ccdUL;
        k ^= k >> 33;
        k *= 0xc4ceb9fe1a85ec53UL;
        return k ^ (k >> 33);
    }
}
