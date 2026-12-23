#nullable enable
using System;
using System.Collections.Generic;
using System.Text;

namespace Vanta.Games.GTA6.Integration.Text;

/// <summary>
/// Tabela de texto do jogo (UI, legendas, itens, telefone, falas): recurso 0x7a sem nome, uma copia por idioma.
/// Tres blocos: 0xa8478889 (um ref de 16 bytes por string; u64 em +8 = (offset &lt;&lt; 20) | numero do bloco, contado de 1),
/// 0x101 (mapa hash de slots de 16 bytes: {u32 hash do rotulo, u32 0, u64 (indice &lt;&lt; 24) | 1}) e 0x10 (blob UTF-8, strings terminadas em NUL,
/// em paginas de ate 1 MiB: tabelas grandes tem varios blocos 0x10). O hash do rotulo e joaat(minusculas).
/// </summary>
public static class TextTable
{
    const uint StringRefs = 0xa8478889;
    const uint HashMap = 0x101;
    const uint Blob = 0x10;

    static ulong U64(byte[] b, long o) => o >= 0 && o + 8 <= b.Length ? BitConverter.ToUInt64(b, (int)o) : 0;
    static uint U32(byte[] b, long o) => o >= 0 && o + 4 <= b.Length ? BitConverter.ToUInt32(b, (int)o) : 0;
    static ushort U16(byte[] b, long o) => o >= 0 && o + 2 <= b.Length ? BitConverter.ToUInt16(b, (int)o) : (ushort)0;

    /// <summary>Blocos de um recurso 0x7a na ordem da tabela de blocos; null para os fora da pagina de sistema.</summary>
    static List<(uint Hash, int At, int Size)?> BlockTable(byte[] b)
    {
        var res = new List<(uint, int, int)?>();
        ulong t = U64(b, 0x38);
        if (b.Length < 0x40 || b[0x10] != (byte)'0' || b[0x11] != (byte)'D' || b[0x12] != (byte)'R' || b[0x13] != (byte)'P' || b[0x14] != (byte)'z' || t >> 28 != 5)
            return res;
        long tab = (long)(t & 0x0FFF_FFFF);
        int n = U16(b, 0x4C);
        for (int i = 0; i < n; i++)
        {
            long o = tab + 16L * i;
            ulong p = U64(b, o + 8);
            long at = (long)(p & 0x0FFF_FFFF);
            long size = U32(b, o + 4);
            if (p >> 28 == 5 && at + size <= b.Length) res.Add((U32(b, o), (int)at, (int)size));
            else res.Add(null);
        }
        return res;
    }

    static (uint Hash, int At, int Size)? Find(List<(uint Hash, int At, int Size)?> t, uint h)
    {
        foreach (var x in t) if (x is { } v && v.Hash == h) return v;
        return null;
    }

    /// <summary>
    /// Check on the system page alone: its block table lists the three text-table blocks (the blocks themselves may
    /// lie in later pages). Used to pick the tables among the meta resources of an archive index.
    /// </summary>
    public static bool HasTextBlocks(byte[] sys)
    {
        ulong t = U64(sys, 0x38);
        if (sys.Length < 0x50 || sys[0x10] != (byte)'0' || sys[0x11] != (byte)'D' || sys[0x12] != (byte)'R' || sys[0x13] != (byte)'P' || sys[0x14] != (byte)'z' || t >> 28 != 5)
            return false;
        long tab = (long)(t & 0x0FFF_FFFF);
        int n = U16(sys, 0x4C);
        bool refs = false, map = false, blob = false;
        for (int i = 0; i < n && tab + 16L * i + 16 <= sys.Length; i++)
        {
            long o = tab + 16L * i;
            if (U64(sys, o + 8) >> 28 != 5) continue;
            uint h = U32(sys, o);
            refs |= h == StringRefs;
            map |= h == HashMap;
            blob |= h == Blob;
        }
        return refs && map && blob;
    }

    /// <summary>Teste barato: o recurso tem os tres blocos de uma tabela de texto.</summary>
    public static bool IsTextTable(byte[] b)
    {
        var t = BlockTable(b);
        return Find(t, StringRefs) != null && Find(t, HashMap) != null && Find(t, Blob) != null;
    }

    /// <summary>Decodifica uma tabela (o recurso inteiro, descomprimido): hash do rotulo -> string, ordenado por hash. Lanca InvalidDataException se nao for tabela.</summary>
    public static SortedDictionary<uint, string> Parse(byte[] b)
    {
        var table = BlockTable(b);
        var refs = Find(table, StringRefs);
        var map = Find(table, HashMap);
        if (refs == null || map == null || Find(table, Blob) == null) throw new System.IO.InvalidDataException("not a text table");
        int n = refs.Value.Size / 16;
        var labels = new List<(uint Hash, int Index)>();
        for (int o = map.Value.At; o + 16 <= map.Value.At + map.Value.Size; o += 16)
        {
            uint h = U32(b, o), z = U32(b, o + 4);
            ulong v = U64(b, o + 8);
            if (h != 0 && z == 0 && (v & 0xFF_FFFF) == 1)
            {
                int i = (int)(v >> 24);
                if (i < n) labels.Add((h, i));
            }
        }
        if (labels.Count == 0 && n > 0) throw new System.IO.InvalidDataException("hash map has no entries");
        var outp = new SortedDictionary<uint, string>();
        foreach (var (h, i) in labels)
        {
            ulong r = U64(b, refs.Value.At + 16L * i + 8);
            long at = (long)(r >> 20);
            int blk = (int)(r & 0xF_FFFF);
            if (blk < 1 || blk > table.Count || table[blk - 1] is not { } bl || bl.Hash != Blob)
                throw new System.IO.InvalidDataException($"string ref {i} names block {blk}, not a string blob");
            if (at > bl.Size) throw new System.IO.InvalidDataException("string offset past the blob");
            int start = bl.At + (int)at, end = start;
            int limit = bl.At + bl.Size;
            while (end < limit && b[end] != 0) end++;
            // Invalid UTF-8 bytes become U+FFFD (the default .NET decoder behaviour).
            outp[h] = Encoding.UTF8.GetString(b, start, end - start);
        }
        return outp;
    }

    /// <summary>Tira a marcacao inline (~...~) e junta as pecas com um espaco: ~n~ e ~sl:..~ viram espaco, os outros codigos somem.</summary>
    public static string Plain(string s)
    {
        var o = new StringBuilder();
        var rest = s.AsSpan();
        while (true)
        {
            int i = rest.IndexOf('~');
            if (i < 0) break;
            o.Append(rest[..i]);
            var tail = rest[(i + 1)..];
            int j = tail.IndexOf('~');
            if (j < 0)
            {
                o.Append(rest[i..]);
                rest = default;
                break;
            }
            var code = tail[..j];
            if (code.SequenceEqual("n") || code.StartsWith("sl:")) o.Append(' ');
            rest = tail[(j + 1)..];
        }
        o.Append(rest);
        return string.Join(' ', o.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
