using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Vanta.Games.GTA6.Integration.Ped;

// Port de SixNG (GPL-3.0): crates/sixng-core/src/resource.rs (Resource::load, read_sys, sys_off, gfx_off). Ver NOTICE.md.
// shortcut: le os streams zlib em sequencia a partir do offset do recurso (sem o indice de carving do SixNG)
// e nao trata streams brutos (sem zlib); upgrade: usar `streams` do indice do SixNG se algum recurso falhar.

/// <summary>Recurso RAGE do packs.rpf: pagina de sistema (ponteiros 0x5xxxxxxx) e paginas graficas (0x6xxxxxxx).</summary>
public sealed class PedResource
{
    public byte[] Sys = Array.Empty<byte>();
    public byte[] Gfx = Array.Empty<byte>();

    public ushort U16(int o) => o >= 0 && o + 2 <= Sys.Length ? BinaryPrimitives.ReadUInt16LittleEndian(Sys.AsSpan(o)) : (ushort)0;
    public uint U32(int o) => o >= 0 && o + 4 <= Sys.Length ? BinaryPrimitives.ReadUInt32LittleEndian(Sys.AsSpan(o)) : 0u;
    public ulong U64(int o) => o >= 0 && o + 8 <= Sys.Length ? BinaryPrimitives.ReadUInt64LittleEndian(Sys.AsSpan(o)) : 0ul;
    public float F32(int o) => BitConverter.UInt32BitsToSingle(U32(o));

    public int? SysOff(ulong ptr)
    {
        if (ptr >> 28 == 5) { var o = (int)(ptr & 0x0FFFFFFF); if (o < Sys.Length) return o; }
        return null;
    }

    public int? GfxOff(ulong ptr)
    {
        if (ptr >> 28 == 6) { var o = (int)(ptr & 0x0FFFFFFF); if (o <= Gfx.Length) return o; }
        return null;
    }

    static uint Adler32(byte[] d)
    {
        uint a = 1, b = 0;
        int i = 0;
        while (i < d.Length)
        {
            int n = Math.Min(5552, d.Length - i);
            for (int k = 0; k < n; k++) { a += d[i + k]; b += a; }
            a %= 65521; b %= 65521; i += n;
        }
        return (b << 16) | a;
    }

    /// <summary>Inflate de um stream zlib em <paramref name="at"/>; devolve os bytes e quantos bytes comprimidos usou (achado pelo adler32 final).</summary>
    static (byte[] Data, int Consumed)? Inflate(FileStream fs, long at)
    {
        if (at + 2 > fs.Length) return null;
        for (int window = 1 << 20; ; window <<= 3)
        {
            fs.Position = at;
            var raw = new byte[(int)Math.Min(window, fs.Length - at)];
            int got = fs.Read(raw, 0, raw.Length);
            if (got < 2 || raw[0] != 0x78 || (raw[1] != 0x9C && raw[1] != 0xDA && raw[1] != 0x01 && raw[1] != 0x5E)) return null;
            byte[] dec;
            try
            {
                using var zs = new ZLibStream(new MemoryStream(raw, 0, got), CompressionMode.Decompress);
                using var o = new MemoryStream();
                zs.CopyTo(o);
                dec = o.ToArray();
            }
            catch { dec = Array.Empty<byte>(); }
            uint ad = Adler32(dec);
            for (int p = 6; p + 4 <= got; p++)
                if (dec.Length > 0 && raw[p] == (byte)(ad >> 24) && raw[p + 1] == (byte)(ad >> 16) && raw[p + 2] == (byte)(ad >> 8) && raw[p + 3] == (byte)ad)
                    return (dec, p + 4);
            if (got < window || window >= 1 << 28) return null; // leu tudo e nao fechou
        }
    }
    /// <summary>Carrega o recurso em <paramref name="offset"/> (id <c>packs.rpf@offset</c>).</summary>
    public static PedResource Load(string archivePath, long offset, int maxStreams = 48, bool sysOnly = false)
    {
        using var fs = File.Open(archivePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var chunks = new List<byte[]>();
        long cur = offset;
        long total = 0;
        for (int i = 0; i < maxStreams; i++)
        {
            var r = Inflate(fs, cur);
            if (r is null || r.Value.Data.Length == 0) break;
            var dec = r.Value.Data;
            if (i > 0 && dec.Length >= 16)
            {
                // inicio do proximo recurso: 8 bytes zero e ponteiro de sistema (mesmo teste do Vanta)
                ulong q0 = BinaryPrimitives.ReadUInt64LittleEndian(dec.AsSpan(0, 8));
                ulong q1 = BinaryPrimitives.ReadUInt64LittleEndian(dec.AsSpan(8, 8));
                if (q0 == 0 && q1 >= 0x50000000UL && q1 < 0x51000000UL && (long)(q1 & 0x0FFFFFFF) < total) break;
            }
            chunks.Add(dec);
            total += dec.Length;
            cur = (cur + r.Value.Consumed + 15) & ~15L;
        }
        if (chunks.Count == 0) throw new InvalidDataException($"sem stream zlib em {archivePath}@{offset:x}");

        // read_sys: o primeiro stream e a pagina de sistema; segue anexando enquanto o ponteiro do mapa de paginas (+8) cai fora
        var sys = new List<byte>(chunks[0]);
        int n = 1;
        ulong pm = sys.Count >= 16 ? BinaryPrimitives.ReadUInt64LittleEndian(chunks[0].AsSpan(8, 8)) : 0;
        if (pm >> 28 == 5)
        {
            int need = (int)(pm & 0x0FFFFFFF) + 8;
            while (sys.Count < need && n < chunks.Count) sys.AddRange(chunks[n++]);
        }
        // continuacao de sys alcancada so por outros ponteiros (varios alvos alinhados em 8 dentro do proximo stream)
        while (n < chunks.Count)
        {
            int len = sys.Count, next = chunks[n].Length, targets = 0;
            bool exactStart = false;
            var arr = sys.ToArray();
            for (int p = 0; p + 8 <= arr.Length; p += 8)
            {
                ulong v = BinaryPrimitives.ReadUInt64LittleEndian(arr.AsSpan(p, 8));
                if (v >> 28 != 5 || (v & 3) != 0) continue;
                int t = (int)(v & 0x0FFFFFFF);
                if (t >= len && t < len + next) { targets++; if (t == len) exactStart = true; }
            }
            exactStart &= next <= 1 << 20;
            if (targets < Math.Max(2, next / 65536) && !exactStart) break;
            sys.AddRange(chunks[n++]);
        }
        var res = new PedResource { Sys = sys.ToArray() };
        var gfx = new List<byte>();
        for (; !sysOnly && n < chunks.Count; n++) gfx.AddRange(chunks[n]);
        res.Gfx = gfx.ToArray();
        return res;
    }
}



