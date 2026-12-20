#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Concentus;

namespace Vanta.Games.GTA6.Integration.Audio;

// Port of SixNG (GPL-3.0), commit fe174a96: crates/sixng-core/src/audio.rs (decode, wav, pcm_wav, ogg_crc, ogg_page,
// ogg_opus, xma2_frames, xma2_riff, pre_skip). Opus is decoded by Concentus (BSD-3-Clause, managed C# port of libopus).
// See Integration\Audio\NOTICE.md.

/// <summary>Decoded audio: interleaved signed 16-bit samples.</summary>
public sealed record AwcPcm(int Channels, int Rate, short[] Samples)
{
    public int Frames => Channels == 0 ? 0 : Samples.Length / Channels;
}

/// <summary>Decoding and lossless export of AWC streams.</summary>
public static class AwcCodec
{
    /// <summary>Opus default encoder delay: the split between start delay and end padding is not stored, so this is skipped and the end trimmed to the count.</summary>
    public const int PreSkip = 312;
    const int MaxFrame = 5760;

    /// <summary>Decodes Opus packets at 48 kHz (pre-skip removed, trimmed to <paramref name="frames"/> per channel when nonzero).</summary>
    public static AwcPcm DecodeOpus(IReadOnlyList<byte[]> packets, uint frames)
    {
        int ch = AwcBank.PacketChannels(packets);
        OpusCodecFactory.AttemptToUseNativeLibrary = false; // managed decoder only, nothing native is loaded
        var dec = OpusCodecFactory.CreateDecoder(48000, ch);
        var pcm = new List<short>(packets.Count * 960 * ch);
        var buf = new short[MaxFrame * ch];
        int lastN = 960;
        foreach (var p in packets)
        {
            int n;
            try
            {
                n = dec.Decode(p, buf, MaxFrame, false);
                lastN = Math.Max(n, 120);
            }
            catch (Exception)
            {
                // keep timing: a damaged packet decodes as concealment
                try { n = dec.Decode(ReadOnlySpan<byte>.Empty, buf, lastN, false); }
                catch (Exception) { n = 0; }
            }
            for (int i = 0; i < n * ch; i++) pcm.Add(buf[i]);
        }
        int skip = Math.Min(PreSkip * ch, pcm.Count);
        pcm.RemoveRange(0, skip);
        if (frames > 0 && (long)frames * ch < pcm.Count) pcm.RemoveRange((int)(frames * ch), pcm.Count - (int)(frames * ch));
        return new AwcPcm(ch, 48000, pcm.ToArray());
    }

    /// <summary>16-bit PCM WAV.</summary>
    public static byte[] Wav(AwcPcm pcm)
    {
        int data = pcm.Samples.Length * 2;
        var o = new MemoryStream(44 + data);
        var w = new BinaryWriter(o);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + data);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16);
        w.Write((ushort)1);
        w.Write((ushort)pcm.Channels);
        w.Write(pcm.Rate);
        w.Write(pcm.Rate * pcm.Channels * 2);
        w.Write((ushort)(pcm.Channels * 2));
        w.Write((ushort)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(data);
        foreach (var s in pcm.Samples) w.Write(s);
        w.Flush();
        return o.ToArray();
    }

    /// <summary>PCM16 or float32 stream data as stored, cut to the format's sample count, as WAV (bit-exact).</summary>
    public static byte[] PcmWav(byte[] data, AwcStream s)
    {
        int ch = Math.Max(1, s.Channels);
        (int bytes, ushort tag) = s.Layout switch
        {
            AwcLayout.Pcm16 => (2, (ushort)1),
            AwcLayout.PcmFloat => (4, (ushort)3),
            _ => throw new InvalidDataException($"stream {s.Id:x8}: layout {s.Layout} is not PCM"),
        };
        int block = bytes * ch;
        long n = Math.Min((long)s.Samples * block, data.Length / block * (long)block);
        if (s.Rate == 0 || n == 0) throw new InvalidDataException($"stream {s.Id:x8}: empty PCM stream");
        bool isFloat = tag == 3;
        int fmtLen = isFloat ? 18 : 16, factLen = isFloat ? 12 : 0;
        var o = new MemoryStream();
        var w = new BinaryWriter(o);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write((uint)(4 + 8 + fmtLen + factLen + 8 + n));
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(fmtLen);
        w.Write(tag);
        w.Write((ushort)ch);
        w.Write(s.Rate);
        w.Write(s.Rate * block);
        w.Write((ushort)block);
        w.Write((ushort)(bytes * 8));
        if (isFloat)
        {
            w.Write((ushort)0);
            w.Write(Encoding.ASCII.GetBytes("fact"));
            w.Write(4);
            w.Write((uint)(n / block));
        }
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write((uint)n);
        w.Write(data, 0, (int)n);
        w.Flush();
        return o.ToArray();
    }

    /// <summary>Converts a PCM16/float32 stream to 16-bit samples for playback.</summary>
    public static AwcPcm DecodePcm(byte[] data, AwcStream s)
    {
        int ch = Math.Max(1, s.Channels);
        int bytes = s.Layout == AwcLayout.PcmFloat ? 4 : 2;
        long count = Math.Min((long)s.Samples * ch, data.Length / bytes);
        var outp = new short[count];
        for (int i = 0; i < count; i++)
        {
            if (bytes == 2) outp[i] = BitConverter.ToInt16(data, 2 * i);
            else outp[i] = (short)Math.Clamp(Math.Round(BitConverter.ToSingle(data, 4 * i) * 32768.0), -32768, 32767);
        }
        return new AwcPcm(ch, s.Rate, outp);
    }

    static uint OggCrc(ReadOnlySpan<byte> data)
    {
        uint crc = 0;
        foreach (byte b in data)
        {
            crc ^= (uint)b << 24;
            for (int i = 0; i < 8; i++) crc = (crc & 0x8000_0000) != 0 ? (crc << 1) ^ 0x04C1_1DB7 : crc << 1;
        }
        return crc;
    }

    static void OggPage(MemoryStream o, uint serial, uint seq, ulong granule, byte flags, byte[] packet)
    {
        var lacing = new List<byte>();
        int n = packet.Length;
        while (true)
        {
            if (n >= 255) { lacing.Add(255); n -= 255; }
            else { lacing.Add((byte)n); break; }
        }
        var page = new MemoryStream();
        var w = new BinaryWriter(page);
        w.Write(Encoding.ASCII.GetBytes("OggS"));
        w.Write((byte)0);
        w.Write(flags);
        w.Write(granule);
        w.Write(serial);
        w.Write(seq);
        w.Write(0u);
        w.Write((byte)lacing.Count);
        w.Write(lacing.ToArray());
        w.Write(packet);
        w.Flush();
        var bytes = page.ToArray();
        BitConverter.TryWriteBytes(bytes.AsSpan(22, 4), OggCrc(bytes));
        o.Write(bytes);
    }

    /// <summary>Lossless remux of Opus packets into an Ogg Opus file; <paramref name="frames"/> per channel trims the last granule.</summary>
    public static byte[] OggOpus(IReadOnlyList<byte[]> packets, uint frames, string title)
    {
        int ch = AwcBank.PacketChannels(packets);
        const uint serial = 0x564E5441; // "ATNV"
        var o = new MemoryStream();
        var head = new MemoryStream();
        var hw = new BinaryWriter(head);
        hw.Write(Encoding.ASCII.GetBytes("OpusHead"));
        hw.Write((byte)1);
        hw.Write((byte)ch);
        hw.Write((ushort)PreSkip);
        hw.Write(48000u);
        hw.Write((short)0);
        hw.Write((byte)0);
        hw.Flush();
        OggPage(o, serial, 0, 0, 0x02, head.ToArray());
        var tags = new MemoryStream();
        var tw = new BinaryWriter(tags);
        var vendor = Encoding.ASCII.GetBytes("vanta");
        tw.Write(Encoding.ASCII.GetBytes("OpusTags"));
        tw.Write(vendor.Length);
        tw.Write(vendor);
        var c = Encoding.UTF8.GetBytes("TITLE=" + title);
        tw.Write(1);
        tw.Write(c.Length);
        tw.Write(c);
        tw.Flush();
        OggPage(o, serial, 1, 0, 0, tags.ToArray());
        ulong gran = PreSkip;
        ulong end = frames > 0 ? PreSkip + (ulong)frames : ulong.MaxValue;
        for (int i = 0; i < packets.Count; i++)
        {
            gran += (ulong)AwcBank.PacketSamples(packets[i]);
            bool last = i + 1 == packets.Count;
            OggPage(o, serial, (uint)(2 + i), last ? Math.Min(gran, end) : gran, last ? (byte)0x04 : (byte)0, packets[i]);
        }
        return o.ToArray();
    }

    /// <summary>XMA frames that start in each 2 KiB packet: top 6 bits of the big-endian packet header.</summary>
    public static uint Xma2Frames(byte[] data)
    {
        uint n = 0;
        for (int p = 0; p + AwcBank.Xma2Packet <= data.Length; p += AwcBank.Xma2Packet) n += (uint)(data[p] >> 2);
        return n;
    }

    /// <summary>Lossless remux of an XMA2 stream into RIFF WAVE with an XMA2WAVEFORMATEX header (.xma). Vanta does not decode XMA2.</summary>
    public static byte[] Xma2Riff(byte[] data, AwcStream s)
    {
        int ch = Math.Max(1, s.Channels);
        if (data.Length == 0 || data.Length % AwcBank.Xma2Packet != 0)
            throw new InvalidDataException($"stream {s.Id:x8}: XMA2 data is not whole 2 KiB packets ({data.Length} bytes)");
        if (ch > 2 || s.Rate == 0) throw new InvalidDataException($"stream {s.Id:x8}: unexpected XMA2 format ({ch} ch, {s.Rate} Hz)");
        uint encoded = Xma2Frames(data) * 512;
        uint samples = Math.Min(s.Samples, encoded);
        uint n = (uint)data.Length;
        uint avg = samples > 0 ? (uint)((ulong)n * (uint)s.Rate / samples) : 0;
        var o = new MemoryStream();
        var w = new BinaryWriter(o);
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(4 + 8 + 52 + 8 + n);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(52u);
        w.Write((ushort)0x0166); // WAVE_FORMAT_XMA2
        w.Write((ushort)ch);
        w.Write((uint)s.Rate);
        w.Write(avg);
        w.Write((ushort)(2 * ch));
        w.Write((ushort)16);
        w.Write((ushort)34);
        w.Write((ushort)1); // NumStreams
        w.Write(ch == 1 ? 0x4u : 0x3u); // ChannelMask
        w.Write(encoded); // SamplesEncoded
        w.Write(n); // BytesPerBlock
        w.Write(0u); // PlayBegin
        w.Write(samples); // PlayLength
        w.Write(0u); // LoopBegin
        w.Write(0u); // LoopLength
        w.Write((byte)0); // LoopCount
        w.Write((byte)4); // EncoderVersion
        w.Write((ushort)1); // BlockCount
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(n);
        w.Write(data);
        w.Flush();
        return o.ToArray();
    }
}
