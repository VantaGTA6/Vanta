#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Video;

/// <summary>
/// Bink videos stored as they are in an archive (movies.rpf): each starts on a 4 KiB boundary, the next one at the first
/// boundary after its end. The header describes them; the pictures are not decoded here.
/// </summary>
public static class BinkFiles
{
    const int Align = 4096, HeadBytes = 4096;

    /// <summary>The video whose first bytes are <paramref name="b"/>, or null when they are not one.</summary>
    public static VideoItem? Parse(ReadOnlySpan<byte> b, string archive, long offset, long left)
    {
        if (b.Length < 64) return null;
        bool second = b[..3].SequenceEqual("KB2"u8);
        if (!second && !b[..3].SequenceEqual("BIK"u8) || b[3] is < (byte)'a' or > (byte)'z') return null;
        static uint U(ReadOnlySpan<byte> d, int o) => o + 4 <= d.Length ? BinaryPrimitives.ReadUInt32LittleEndian(d[o..]) : 0;
        long size = U(b, 4) + 8L;
        uint frames = U(b, 8), width = U(b, 20), height = U(b, 24), rate = U(b, 28), per = U(b, 32), tracks = U(b, 40);
        if (size > left || size < 64 || frames == 0 || frames != U(b, 16) || width is < 16 or > 8192 || height is < 16 or > 8192 || rate == 0 || per == 0 || tracks > 16) return null;
        // per track: the largest decoded block, then rate and flags, then the id; the frame offsets follow
        int at = second ? 48 : 44, n = (int)tracks, table = at + 12 * n;
        long first = U(b, table) & ~1u;
        if (first < table || first > table + (frames + 1L) * 4 + 64) return null;
        var sound = new VideoSound[n];
        for (int i = 0; i < n; i++)
        {
            uint f = U(b, at + 4 * n + 4 * i);
            sound[i] = new VideoSound(U(b, at + 8 * n + 4 * i), (int)(f & 0xFFFF), (f >> 16 & 0x2000) != 0);
        }
        return new VideoItem(archive, offset, size, Encoding.ASCII.GetString(b[..4]), (int)width, (int)height, (int)frames, rate / (double)per, sound);
    }

    public static List<VideoItem> Scan(Stream s, string archive, Action<long, long>? progress = null, CancellationToken cancel = default)
    {
        var list = new List<VideoItem>();
        var head = new byte[HeadBytes];
        // between videos: many boundaries per read
        var bulk = new byte[8 << 20];
        long at = 0;
        while (at + 64 <= s.Length)
        {
            cancel.ThrowIfCancellationRequested();
            s.Position = at;
            int n = s.ReadAtLeast(head, HeadBytes, false);
            if (Parse(head.AsSpan(0, n), archive, at, s.Length - at) is { } v)
            {
                list.Add(v);
                at = (at + v.Size + Align - 1) / Align * Align;
                progress?.Invoke(at, s.Length);
                continue;
            }
            at += Align;
            s.Position = at;
            n = s.ReadAtLeast(bulk, bulk.Length, false);
            int o = 0;
            while (o + 4 <= n && !bulk.AsSpan(o, 3).SequenceEqual("KB2"u8) && !bulk.AsSpan(o, 3).SequenceEqual("BIK"u8)) o += Align;
            at += o;
            progress?.Invoke(Math.Min(at, s.Length), s.Length);
        }
        return list;
    }

    /// <summary>Copies one video out, first to a temporary name so that a stopped copy leaves no broken file.</summary>
    public static void Save(Stream s, VideoItem v, string path, Action<long, long>? progress = null, CancellationToken cancel = default)
    {
        string part = path + ".part";
        try
        {
            using (var o = File.Create(part))
            {
                var buf = new byte[4 << 20];
                s.Position = v.Offset;
                for (long left = v.Size; left > 0;)
                {
                    cancel.ThrowIfCancellationRequested();
                    int n = (int)Math.Min(left, buf.Length);
                    s.ReadExactly(buf, 0, n);
                    o.Write(buf, 0, n);
                    left -= n;
                    progress?.Invoke(v.Size - left, v.Size);
                }
            }
            File.Move(part, path, true);
        }
        finally { if (File.Exists(part)) File.Delete(part); }
    }
}
