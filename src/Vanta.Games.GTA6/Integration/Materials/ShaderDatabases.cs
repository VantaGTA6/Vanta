using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace Vanta.Games.GTA6.Integration.Materials;

/// <summary>One record of a shader variable table.</summary>
public readonly record struct ShaderVar(byte Kind, byte Dim, ushort Index, uint A, uint B, uint C, uint Name, uint Alias)
{
    /// <summary>Scope flags (second byte of <see cref="A"/>): 0x80 marks a material resource.</summary>
    public byte Flags => (byte)(A >> 8);

    public bool IsConstantBuffer => (Kind & 0x7f) == 0x30;

    /// <summary>
    /// A texture the material supplies: flag 0x80 and a texture kind. The low byte of the index is its slot in the
    /// material's texture list; kind bit 0x40 marks an array.
    /// </summary>
    public bool IsMaterialTexture => (Flags & 0x80) != 0 && (Kind & 0x3f) == 0x02;

    public int TextureSlot => (byte)Index;
    public bool IsArray => (Kind & 0x40) != 0;
}

/// <summary>
/// A variable table: resource records, then the members of the constant buffers, then 8-byte entries and a block
/// of strings and default values (<see cref="Tail"/>).
/// </summary>
public sealed class ShaderVarTable
{
    public ShaderVar[] Resources { get; init; }
    public ShaderVar[] Members { get; init; }
    /// <summary>Bytes after the records (the entries, then names and default values).</summary>
    public byte[] Tail { get; init; }

    int RecordCount => Resources.Length + Members.Length;

    /// <summary>Members of the constant buffer at <c>Resources[i]</c>: count in the low byte of A, byte distance from its record to the first member in the high half.</summary>
    public int MemberCount(int i)
    {
        var r = Resources[i];
        if (!r.IsConstantBuffer) return 0;
        long n = r.A & 0xff;
        long first = i + (r.A >> 16) / 24 - Resources.Length;
        if (first < 0 || first + n > Members.Length) return 0;
        return (int)n;
    }

    /// <summary>Name of the sampler at <c>Resources[i]</c>: its B is the byte distance from its record to a NUL-terminated name in the tail.</summary>
    public string SamplerName(int i)
    {
        var r = Resources[i];
        if (r.Kind != 0x23) return null;
        long at = 24L * i + r.B - 24L * RecordCount;
        if (at < 0 || at > Tail.Length) return null;
        int end = Array.IndexOf(Tail, (byte)0, (int)at);
        if (end < 0 || end == at) return null;
        try { return new UTF8Encoding(false, true).GetString(Tail, (int)at, end - (int)at); }
        catch (DecoderFallbackException) { return null; }
    }
}

/// <summary>An effect (a material's shader) of a shader database.</summary>
public sealed class ShaderEffect
{
    public string Name { get; init; }
    /// <summary>Index of its database in the archive.</summary>
    public int Database { get; init; }
    /// <summary>Program numbers per stage section (vertex/mesh, pixel, geometry, two unused, compute).</summary>
    public uint[][] Programs { get; init; }
    /// <summary>Null when the effect's table has no records.</summary>
    public ShaderVarTable Table { get; init; }
}

/// <summary>
/// Reads the shader databases stored uncompressed in shaders.rpf: each compiled program's declarations and each
/// effect's variable table (textures by material slot, samplers, constant buffers) and program lists.
/// <para>
/// Layout, little-endian. A database starts with "SGD5" and a u64 id, then a u32 count of shared parameter blocks
/// (each u32 size + bytes; a block's u32 at 16 is its key), a sized variable table shared by its effects, six
/// program sections (u32 count + program records) and a u32 effect count with the effect records.
/// </para>
/// <para>
/// Program record: u8 n, n-1 name bytes, NUL, u8 kind, u32 size, u32 0x000ddce7, u32 size, u32 unpacked size,
/// size bytes (deflate data with a 12-byte trailer), a 140-byte state block and a variable table.
/// </para>
/// <para>
/// Variable table: u32 size, u16 resources, u16 members, u16 entries, u16 (low half of size); then 24-byte records
/// (u8 kind, u8 dim, u16 index, u32 a, b, c, u32 name hash, u32 parameter hash), the 8-byte entries and the tail.
/// </para>
/// <para>
/// Effect record: u8 n, name, NUL, u32 loaded size, six lists (u32 n + n program numbers), 0x50 bytes, four state
/// tables (u32 count + items of 16, 24, 0x44, 0x24 bytes), u32 count + technique words, u32 count + 24-byte passes,
/// u32 count + words, a u32 (0x80000000, or the size of a block that follows), the sized variable table, a second
/// sized table, a u32 whose low 24 bits count parameter blocks (each u32 size + bytes, or 0x80000000 + a shared
/// key), and a sized name table for techniques and passes. A technique word holds its name offset in bits 0..14 and
/// its pass count in bits 24..31; a pass names itself with the u16 at 14. A record that does not read ends the
/// database's effect list.
/// </para>
/// </summary>
public sealed class ShaderDatabases
{
    static readonly byte[] Magic = "SGD5"u8.ToArray();
    const uint ProgramMagic = 0x000ddce7;
    const int ProgramStateBytes = 140;
    const uint SharedBlock = 0x8000_0000;

    public static readonly string[] StageNames = { "vertex_or_mesh", "pixel", "geometry", "section_3", "section_4", "compute" };

    public int DatabaseCount { get; private set; }
    public List<ShaderEffect> Effects { get; } = new();

    /// <summary>Reads every database of the archive bytes. Throws <see cref="InvalidDataException"/> when there is none or one is cut short.</summary>
    public static ShaderDatabases Read(byte[] b, CancellationToken cancel = default)
    {
        var sh = new ShaderDatabases();
        int p = 0;
        while (p < b.Length)
        {
            cancel.ThrowIfCancellationRequested();
            int i = b.AsSpan(p).IndexOf(Magic);
            if (i < 0) break;
            int at = p + i;
            int? end = sh.ReadDatabase(b, at);
            p = Math.Max(end ?? 0, at + 4);
        }
        if (sh.DatabaseCount == 0) throw new InvalidDataException("no shader database found");
        return sh;
    }

    static bool U16(byte[] b, long p, out int v)
    {
        v = 0;
        if (p < 0 || p + 2 > b.Length) return false;
        v = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan((int)p, 2));
        return true;
    }

    static bool U32(byte[] b, long p, out uint v)
    {
        v = 0;
        if (p < 0 || p + 4 > b.Length) return false;
        v = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)p, 4));
        return true;
    }

    /// <summary>A variable table at <paramref name="p"/> (its u32 size), and the offset after it; null if it does not read.</summary>
    static ShaderVarTable ReadTable(byte[] b, long p, out long end)
    {
        end = 0;
        if (!U32(b, p, out uint size) || !U16(b, p + 4, out int na) || !U16(b, p + 6, out int nb) || !U16(b, p + 8, out int ne) || !U16(b, p + 10, out int size2)) return null;
        long recs = 12 + 24L * (na + nb);
        if (size2 != (size & 0xffff) || size < recs - 4 + 8L * ne) return null;
        end = p + 4 + size;
        var vars = new ShaderVar[na + nb];
        for (int i = 0; i < vars.Length; i++)
        {
            long q = p + 12 + 24L * i;
            if (q + 24 > b.Length) return null;
            var s = b.AsSpan((int)q, 24);
            uint t = BinaryPrimitives.ReadUInt32LittleEndian(s);
            vars[i] = new ShaderVar((byte)t, (byte)(t >> 8), (ushort)(t >> 16),
                BinaryPrimitives.ReadUInt32LittleEndian(s[4..]), BinaryPrimitives.ReadUInt32LittleEndian(s[8..]),
                BinaryPrimitives.ReadUInt32LittleEndian(s[12..]), BinaryPrimitives.ReadUInt32LittleEndian(s[16..]),
                BinaryPrimitives.ReadUInt32LittleEndian(s[20..]));
        }
        if (p + recs + 8L * ne > b.Length || p + recs > end || end > b.Length) return null;
        return new ShaderVarTable
        {
            Resources = vars[..na],
            Members = vars[na..],
            Tail = b.AsSpan((int)(p + recs), (int)(end - p - recs)).ToArray(),
        };
    }

    /// <summary>u8 n, n-1 name bytes, NUL: the name and the offset after the NUL; null if not a name.</summary>
    static string ReadName(byte[] b, long p, out long next)
    {
        next = 0;
        if (p < 0 || p >= b.Length) return null;
        int n = b[p];
        if (n < 2 || p + n >= b.Length || b[p + n] != 0) return null;
        for (long i = p + 1; i < p + n; i++)
        {
            byte c = b[i];
            if (!(char.IsAsciiLetterOrDigit((char)c) || c is (byte)'_' or (byte)':' or (byte)'.')) return null;
        }
        next = p + n + 1;
        return Encoding.ASCII.GetString(b, (int)p + 1, n - 1);
    }

    /// <summary>A program record at <paramref name="p"/>: the offset after it, or -1 if it does not read.</summary>
    static long SkipProgram(byte[] b, long p)
    {
        if (ReadName(b, p, out long q) == null) return -1;
        if (!U32(b, q + 1, out uint size) || !U32(b, q + 5, out uint magic) || !U32(b, q + 9, out uint size2)) return -1;
        if (magic != ProgramMagic || size2 != size || size < 12) return -1;
        long end = q + 17 + size;
        if (end > b.Length) return -1;
        return ReadTable(b, end + ProgramStateBytes, out long next) == null ? -1 : next;
    }

    /// <summary>Reads a database at <paramref name="p"/> (its magic): the offset after it, or null if none starts there.</summary>
    int? ReadDatabase(byte[] b, int p)
    {
        var c = new Cursor(b, p);
        if (!c.Take(4, out int m) || !b.AsSpan(m, 4).SequenceEqual(Magic) || !c.Take(8, out _)) return null;
        if (!c.U32(out uint shared)) return null;
        for (uint i = 0; i < shared; i++)
        {
            if (!c.Sized(out int s, out int len) || len < 20) return null;
        }
        long tableAt = c.P;
        if (!c.Sized(out _, out _)) return null;
        if (!U32(b, c.P, out uint n0)) return null;
        if (n0 > 0 && SkipProgram(b, c.P + 4) < 0) return null;

        int database = DatabaseCount;
        long q = c.P;
        var counts = new int[6];
        for (int s = 0; s < 6; s++)
        {
            if (!U32(b, q, out uint n)) throw new InvalidDataException($"shader database at 0x{p:x}: section {s} is cut short");
            q += 4;
            counts[s] = (int)n;
            for (uint i = 0; i < n; i++)
            {
                long next = SkipProgram(b, q);
                if (next < 0) throw new InvalidDataException($"shader database at 0x{p:x}: section {s} program {i} at 0x{q:x} does not read");
                q = next;
            }
        }
        if (!U32(b, q, out uint stated)) throw new InvalidDataException($"shader database at 0x{p:x}: no effect count");
        q += 4;
        for (uint i = 0; i < stated; i++)
        {
            var e = ReadEffect(b, q, counts, database, out long next);
            if (e == null) break;
            Effects.Add(e);
            q = next;
        }
        DatabaseCount++;
        return (int)Math.Min(q, int.MaxValue);
    }

    static ShaderEffect ReadEffect(byte[] b, long p, int[] counts, int database, out long next)
    {
        next = 0;
        string name = ReadName(b, p, out long q);
        if (name == null || name.Contains(':')) return null;
        q += 4; // loaded size
        var programs = new uint[6][];
        for (int k = 0; k < 6; k++)
        {
            if (!U32(b, q, out uint n) || n > counts[k]) return null;
            q += 4;
            var list = new uint[n];
            for (int i = 0; i < n; i++)
            {
                if (!U32(b, q + 4L * i, out uint v) || v >= counts[k]) return null;
                list[i] = v;
            }
            programs[k] = list;
            q += 4L * n;
        }
        var c = new Cursor(b, q);
        if (!c.Take(0x50, out _)) return null;
        foreach (int itemSize in new[] { 16, 24, 0x44, 0x24 })
            if (!c.Items(itemSize, out _, out _)) return null;
        if (!c.Items(4, out int techAt, out int techCount)) return null;
        if (!c.Items(24, out int passAt, out int passCount)) return null;
        if (!c.Items(4, out _, out _)) return null;
        if (!c.U32(out uint first)) return null;
        if (first != SharedBlock && !c.Take(first, out _)) return null;

        long at = c.P;
        if (!c.Sized(out _, out _)) return null;
        var table = ReadTable(b, at, out long tableEnd);
        if (table != null && (tableEnd != c.P || table.Resources.Length + table.Members.Length == 0)) table = null;
        if (!c.Sized(out _, out _)) return null; // second table (one constant buffer)
        if (!c.U32(out uint blockWord)) return null;
        uint blocks = blockWord & 0xff_ffff;
        for (uint i = 0; i < blocks; i++)
        {
            if (!c.U32(out uint size)) return null;
            if (size == SharedBlock) { if (!c.U32(out _)) return null; }
            else if (!c.Take(size, out _)) return null;
        }
        if (!c.Sized(out int namesAt, out int namesLen)) return null;
        bool HasName(int o) => o <= namesLen && Array.IndexOf(b, (byte)0, namesAt + o, namesLen - o) >= 0;

        // every technique and pass must name itself through the name table, as the passes follow one another
        int pass = 0;
        for (int t = 0; t < techCount; t++)
        {
            uint word = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(techAt + 4 * t, 4));
            int take = Math.Min((int)(word >> 24), passCount - pass);
            for (int k = 0; k < take; k++, pass++)
                if (!HasName(BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(passAt + 24 * pass + 14, 2)))) return null;
            if (!HasName((int)(word & 0x7fff))) return null;
        }
        next = c.P;
        return new ShaderEffect { Name = name, Database = database, Programs = programs, Table = table };
    }

    /// <summary>A forward read position.</summary>
    struct Cursor
    {
        readonly byte[] _b;
        public long P;
        public Cursor(byte[] b, long p) { _b = b; P = p; }

        public bool U32(out uint v)
        {
            if (!ShaderDatabases.U32(_b, P, out v)) return false;
            P += 4;
            return true;
        }

        public bool Take(long n, out int at)
        {
            at = (int)Math.Min(P, int.MaxValue);
            if (n < 0 || P + n > _b.Length) return false;
            P += n;
            return true;
        }

        /// <summary>u32 count and count items of <paramref name="size"/> bytes.</summary>
        public bool Items(int size, out int at, out int count)
        {
            at = 0; count = 0;
            if (!U32(out uint n)) return false;
            count = (int)Math.Min(n, int.MaxValue);
            return Take((long)n * size, out at);
        }

        /// <summary>u32 size and that many bytes.</summary>
        public bool Sized(out int at, out int len)
        {
            at = 0; len = 0;
            if (!U32(out uint n)) return false;
            len = (int)Math.Min(n, int.MaxValue);
            return Take(n, out at);
        }
    }
}
