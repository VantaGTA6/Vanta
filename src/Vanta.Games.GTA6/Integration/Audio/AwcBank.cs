#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Vanta.Games.GTA6.Integration.Names;

namespace Vanta.Games.GTA6.Integration.Audio;

// Port of SixNG (GPL-3.0), commit fe174a96: crates/sixng-core/src/audio.rs (parse_header, read_formats,
// embedded_name, packets, music_channels, packet_samples, packet_channels). The 2 KiB packet framing and the
// optional header tables are also described by rpf9-audio (MIT), commit 33c08397: docs/FORMAT.md, awc.py.
// See Integration\Audio\NOTICE.md.

/// <summary>How a stream's data is laid out, and therefore what Vanta can do with it.</summary>
public enum AwcLayout
{
    /// <summary>No data chunk (metadata only, or a channel entry of a music stream).</summary>
    None,
    /// <summary>Opus packets in 2 KiB blocks: decoded to PCM, exported as WAV or Ogg Opus.</summary>
    Opus,
    /// <summary>Several Opus sub-streams (stems) in large blocks: each stem decoded on its own.</summary>
    Music,
    /// <summary>Signed 16-bit little-endian PCM.</summary>
    Pcm16,
    /// <summary>32-bit float little-endian PCM.</summary>
    PcmFloat,
    /// <summary>XMA2 packets: not decoded, exported as a lossless RIFF XMA2 file (.xma).</summary>
    Xma2,
    /// <summary>Another codec id: not decoded, exported raw.</summary>
    Other,
}

/// <summary>One chunk record: type byte (low byte of a joaat of the chunk name), offset from the bank start, size.</summary>
public readonly record struct AwcChunk(byte Kind, int Offset, int Size);

/// <summary>One stream of a bank.</summary>
public sealed class AwcStream
{
    /// <summary>29-bit stream id: the low 29 bits of the joaat of the wave name.</summary>
    public uint Id { get; init; }
    public List<AwcChunk> Chunks { get; } = new();
    /// <summary>Format chunk sample count. Opus: 48 kHz units over all channels (stereo counts each frame twice).</summary>
    public uint Samples { get; internal set; }
    /// <summary>Rate field of the format chunk (Opus streams decode at 48 kHz whatever it says).</summary>
    public int Rate { get; internal set; }
    public byte Codec { get; internal set; }
    /// <summary>Opus: 1 or 2 (from the first packet). Music: number of stems. PCM/XMA2: the format chunk's count.</summary>
    public int Channels { get; internal set; }
    public AwcLayout Layout { get; internal set; }
    /// <summary>Wave name the bank stores itself (name-tag chunk), checked against <see cref="Id"/>; null if none.</summary>
    public string? Name { get; internal set; }

    public AwcChunk? Chunk(byte kind)
    {
        foreach (var c in Chunks) if (c.Kind == kind) return c;
        return null;
    }

    /// <summary>Frames per channel, the length used for playback and Ogg end trimming.</summary>
    public uint Frames => Layout == AwcLayout.Opus && Channels == 2 ? Samples / 2 : Samples;

    public double Seconds => Layout switch
    {
        AwcLayout.Opus => Frames / 48000.0,
        AwcLayout.Music => Samples / 48000.0,
        _ when Rate > 0 => (double)Samples / Rate,
        _ => 0,
    };

    public string CodecName => Layout switch
    {
        AwcLayout.Opus => "Opus",
        AwcLayout.Music => "Opus (music stems)",
        AwcLayout.Pcm16 => "PCM 16-bit",
        AwcLayout.PcmFloat => "PCM float",
        AwcLayout.Xma2 => "XMA2",
        AwcLayout.Other => $"codec 0x{Codec:x2}",
        _ => "none",
    };

    /// <summary>Hex id, or the wave name when the bank stores it.</summary>
    public string DisplayName => Name ?? $"0x{Id:x8}";
}

/// <summary>One stem of a music stream.</summary>
public sealed record AwcMusicChannel(uint Id, uint Frames, List<byte[]> Packets);

/// <summary>
/// An audio bank (ADAT container, the .awc of RAGE games). Little-endian header: "ADAT", u32 flags, u32 stream count N,
/// u32 header length; then (by flag) a u32 word (0x00400000), N u16 first-chunk indices (0x00010000), N+1 u32 of unknown
/// use (0x00200000); N u32 stream entries (bits 0-28 id, 29-31 chunk count); the u64 chunk records (type 63-56,
/// size 55-28, offset 27-0 from the bank start), ending exactly at the header length.
/// </summary>
public sealed class AwcBank
{
    public const uint Magic = 0x54414441; // "ADAT"
    public const byte ChData = 0x55, ChFormat = 0x76, ChFormatAlt = 0xFA, ChStreamFormat = 0x48, ChPeak = 0x36,
        ChSeek = 0xA3, ChNameTag = 0x5C, ChMarkers = 0xBD;
    public const byte CodecPcm16 = 0, CodecPcmFloat = 2, CodecXma2 = 5, CodecOpus = 11;
    public const int Block = 0x800;
    public const int Xma2Packet = 0x800;

    public byte[] Data { get; }
    public uint Flags { get; }
    public int HeaderLength { get; }
    public List<AwcStream> Streams { get; } = new();

    AwcBank(byte[] data, uint flags, int headerLength)
    {
        Data = data;
        Flags = flags;
        HeaderLength = headerLength;
    }

    public static bool IsAwc(byte[]? b) => b != null && b.Length >= 16 && BitConverter.ToUInt32(b, 0) == Magic;

    static uint U32(byte[] b, int o) => o >= 0 && o + 4 <= b.Length ? BitConverter.ToUInt32(b, o) : 0;
    static ushort U16(byte[] b, int o) => o >= 0 && o + 2 <= b.Length ? BitConverter.ToUInt16(b, o) : (ushort)0;

    /// <summary>Parses a bank (the whole bank, starting at the magic). Throws InvalidDataException when it is not a plausible bank.</summary>
    public static AwcBank Parse(byte[] b)
    {
        if (!IsAwc(b)) throw new InvalidDataException("not an ADAT/AWC bank");
        uint flags = U32(b, 4);
        int n = (int)Math.Min(U32(b, 8), int.MaxValue);
        long hl = U32(b, 12);
        if (flags >> 24 != 0xFF || (flags & 0xFFFF) != 1) throw new InvalidDataException($"unknown AWC flags 0x{flags:x8}");
        if (n == 0 || n > 20000) throw new InvalidDataException($"implausible stream count {n}");
        if (hl < 16 || hl > b.Length) throw new InvalidDataException("AWC header length runs past the data");
        int p = 16;
        if ((flags & 0x0040_0000) != 0) p += 4;
        int[]? first = null;
        if ((flags & 0x0001_0000) != 0)
        {
            first = new int[n];
            for (int i = 0; i < n; i++) first[i] = U16(b, p + 2 * i);
            p += 2 * n;
        }
        if ((flags & 0x0020_0000) != 0) p += 4 * (n + 1);
        var entries = new (uint Id, int Count)[n];
        int total = 0;
        for (int i = 0; i < n; i++)
        {
            uint v = U32(b, p + 4 * i);
            entries[i] = (v & 0x1FFF_FFFF, (int)(v >> 29));
            total += entries[i].Count;
        }
        p += 4 * n;
        if (p + 8L * total != hl) throw new InvalidDataException($"AWC chunk table does not end at the header length 0x{hl:x}");
        if (first != null)
        {
            int acc = 0;
            for (int i = 0; i < n; i++)
            {
                if (first[i] != acc) throw new InvalidDataException("AWC first-chunk table is not cumulative");
                acc += entries[i].Count;
            }
        }
        var bank = new AwcBank(b, flags, (int)hl);
        int k = 0;
        foreach (var (id, count) in entries)
        {
            var s = new AwcStream { Id = id };
            for (int c = 0; c < count; c++, k++)
            {
                ulong r = BitConverter.ToUInt64(b, p + 8 * k);
                var ch = new AwcChunk((byte)(r >> 56), (int)(r & 0x0FFF_FFFF), (int)((r >> 28) & 0x0FFF_FFFF));
                if (ch.Size > 0 && ch.Offset < hl) throw new InvalidDataException("AWC chunk overlaps the header");
                if ((long)ch.Offset + ch.Size > b.Length) throw new InvalidDataException("AWC chunk runs past the data");
                s.Chunks.Add(ch);
            }
            bank.Streams.Add(s);
        }
        foreach (var s in bank.Streams) bank.ReadFormat(s);
        return bank;
    }

    ReadOnlySpan<byte> Bytes(AwcChunk c) => Data.AsSpan(c.Offset, c.Size);

    void ReadFormat(AwcStream s)
    {
        if (s.Chunk(ChNameTag) is { } tag && tag.Size <= 1 << 20)
            s.Name = EmbeddedName(Bytes(tag), s.Id);
        AwcChunk? fc = null;
        foreach (var c in s.Chunks) if ((c.Kind == ChFormat || c.Kind == ChFormatAlt) && c.Size >= 20) { fc = c; break; }
        if (fc is { } f)
        {
            var b = Bytes(f);
            s.Samples = BitConverter.ToUInt32(b);
            s.Rate = BitConverter.ToUInt16(b[8..]);
            if (b.Length >= 0x1E)
            {
                s.Codec = b[0x1C];
                s.Channels = b[0x1D];
            }
            else
            {
                // 20/24-byte forms: the byte at 0x13 (0 = Opus)
                s.Codec = b[0x13] == 0 ? CodecOpus : b[0x13];
            }
        }
        if (s.Chunk(ChStreamFormat) is { } sfc)
        {
            var b = Bytes(sfc);
            int ch = b.Length >= 12 ? (int)BitConverter.ToUInt32(b[8..]) : 0;
            if (ch is >= 0 and <= 64 && b.Length >= 12 + 16 * ch)
            {
                s.Channels = ch;
                if (ch > 0)
                {
                    s.Samples = BitConverter.ToUInt32(b[16..]);
                    s.Rate = BitConverter.ToUInt16(b[22..]);
                    s.Codec = b[24];
                }
            }
        }
        var data = s.Chunk(ChData);
        s.Layout = (data, s.Chunk(ChStreamFormat)) switch
        {
            ({ }, { }) => AwcLayout.Music,
            ({ }, null) => s.Codec switch
            {
                CodecOpus => AwcLayout.Opus,
                CodecPcm16 => AwcLayout.Pcm16,
                CodecPcmFloat => AwcLayout.PcmFloat,
                CodecXma2 => AwcLayout.Xma2,
                _ => AwcLayout.Other,
            },
            _ => AwcLayout.None,
        };
        if (s.Layout == AwcLayout.Opus && data is { Size: >= 3 } d)
            s.Channels = (Data[d.Offset + 2] & 4) != 0 ? 2 : 1; // stereo bit of the first packet's TOC byte
        if (s.Layout == AwcLayout.Music && s.Channels > 0 && data is { Size: >= 0x803 } md)
        {
            // the sample count counts both channels of a stereo stem: keep frames, from the first packet's stereo bit
            long blocks = 0;
            for (int c = 0; c < s.Channels; c++) blocks += U32(Data, md.Offset + 24 * c + 4);
            long hdr = 24L * s.Channels + 4 * blocks;
            long at = md.Offset + (hdr + Block - 1) / Block * Block + 2;
            if (at < Data.Length && (Data[at] & 4) != 0) s.Samples /= 2;
        }
    }

    /// <summary>
    /// The wave name in a name-tag chunk: a NUL-terminated identifier whose joaat's low 29 bits are the stream id and whose full
    /// joaat the chunk also stores. Checked against the stream's own id, so a chance match is about one in 2^61 per string.
    /// </summary>
    public static string? EmbeddedName(ReadOnlySpan<byte> b, uint id)
    {
        int start = 0;
        for (int i = 0; i < b.Length; i++)
        {
            byte c = b[i];
            if (c is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z') or (>= (byte)'0' and <= (byte)'9') or (byte)'_')
                continue;
            if (c == 0 && i - start >= 3)
            {
                string s = System.Text.Encoding.ASCII.GetString(b[start..i]);
                uint h = NameHash.Joaat(s);
                if ((h & 0x1FFF_FFFF) == id && Contains(b, h)) return s;
            }
            start = i + 1;
        }
        return null;
    }

    static bool Contains(ReadOnlySpan<byte> b, uint v)
    {
        Span<byte> needle = stackalloc byte[4];
        BitConverter.TryWriteBytes(needle, v);
        return b.IndexOf(needle) >= 0;
    }

    /// <summary>The data chunk bytes of a stream (empty if none).</summary>
    public byte[] StreamData(AwcStream s) => s.Chunk(ChData) is { } c ? Data.AsSpan(c.Offset, c.Size).ToArray() : Array.Empty<byte>();

    /// <summary>Opus packets of a stream in 2 KiB-block layout: [u16 length][packet] records; a zero length or an overrun ends a block.</summary>
    public List<byte[]> Packets(AwcStream s) => s.Chunk(ChData) is { } c ? Packets(Data, c.Offset, c.Size) : new();

    public static List<byte[]> Packets(byte[] b, int offset, int size)
    {
        var outp = new List<byte[]>();
        int end = Math.Min(b.Length, offset + size);
        for (int blk = offset; blk < end; blk += Block)
        {
            int blkEnd = Math.Min(blk + Block, end);
            int p = blk;
            while (p + 2 <= blkEnd)
            {
                int n = BitConverter.ToUInt16(b, p);
                if (n == 0 || p + 2 + n > blkEnd) break;
                outp.Add(b.AsSpan(p + 2, n).ToArray());
                p += 2 + n;
            }
        }
        return outp;
    }

    /// <summary>
    /// Splits a music stream into its stems. Stream-format chunk: u32 block count, u32 block size, u32 channel count, then
    /// 16 bytes per channel (u32 id, u32 samples, u16 ?, u16 rate, u8 codec, 3 bytes ?). Each block starts with 24 bytes per
    /// channel (u32 -1, u32 2 KiB-block count, u32 skip, u32 samples, u32 0, u32 0) and a u32 seek table per channel, padded to
    /// 2 KiB; then each channel's 2 KiB blocks in turn. Leading packets worth <c>skip</c> samples repeat the previous block's
    /// tail (decoder pre-roll) and are dropped.
    /// </summary>
    public List<AwcMusicChannel> MusicChannels(AwcStream s)
    {
        var sf = s.Chunk(ChStreamFormat) ?? throw new InvalidDataException($"stream {s.Id:x8}: no stream-format chunk");
        var dc = s.Chunk(ChData) ?? throw new InvalidDataException($"stream {s.Id:x8}: no data chunk");
        var f = Data.AsSpan(sf.Offset, sf.Size);
        int nblk = (int)U32(Data, sf.Offset), bsize = (int)U32(Data, sf.Offset + 4), nch = (int)U32(Data, sf.Offset + 8);
        if (nch <= 0 || nch > 64 || f.Length < 12 + 16 * nch || bsize < Block || nblk <= 0 || (long)(nblk - 1) * bsize >= dc.Size)
            throw new InvalidDataException($"stream {s.Id:x8}: unexpected music layout ({nblk} blocks of 0x{bsize:x}, {nch} ch, data 0x{dc.Size:x})");
        var outp = new List<AwcMusicChannel>();
        for (int c = 0; c < nch; c++)
            outp.Add(new AwcMusicChannel(U32(Data, sf.Offset + 12 + 16 * c), U32(Data, sf.Offset + 12 + 16 * c + 4), new List<byte[]>()));
        for (int bi = 0; bi < nblk; bi++)
        {
            int blk = dc.Offset + bi * bsize;
            int blkLen = Math.Min(bsize, dc.Size - bi * bsize);
            var counts = new int[nch];
            long sum = 0;
            for (int c = 0; c < nch; c++) { counts[c] = (int)U32(Data, blk + 24 * c + 4); sum += counts[c]; }
            long hdr = (24L * nch + 4 * sum + Block - 1) / Block * Block;
            if (hdr + Block * sum > blkLen) throw new InvalidDataException($"stream {s.Id:x8}: block {bi} is shorter than its header says");
            int p = blk + (int)hdr;
            for (int c = 0; c < nch; c++)
            {
                long skip = U32(Data, blk + 24 * c + 8);
                foreach (var pk in Packets(Data, p, counts[c] * Block))
                {
                    if (skip > 0)
                    {
                        skip -= PacketSamples(pk);
                        continue;
                    }
                    outp[c].Packets.Add(pk);
                }
                p += counts[c] * Block;
            }
        }
        for (int c = 0; c < outp.Count; c++)
            if (PacketChannels(outp[c].Packets) == 2) outp[c] = outp[c] with { Frames = outp[c].Frames / 2 };
        return outp;
    }

    /// <summary>Samples (at 48 kHz, per channel) in an Opus packet, from its TOC byte (RFC 6716 3.1).</summary>
    public static int PacketSamples(ReadOnlySpan<byte> p)
    {
        if (p.Length == 0) return 0;
        int toc = p[0], cfg = toc >> 3;
        int frame = cfg < 12 ? new[] { 480, 960, 1920, 2880 }[cfg & 3]
            : cfg < 16 ? new[] { 480, 960 }[cfg & 1]
            : new[] { 120, 240, 480, 960 }[cfg & 3];
        int frames = (toc & 3) switch { 0 => 1, 1 or 2 => 2, _ => p.Length > 1 ? p[1] & 0x3F : 0 };
        return frame * frames;
    }

    /// <summary>2 if any packet has the stereo bit set, else 1.</summary>
    public static int PacketChannels(IEnumerable<byte[]> packets)
    {
        foreach (var p in packets) if (p.Length > 0 && (p[0] & 4) != 0) return 2;
        return 1;
    }
}
