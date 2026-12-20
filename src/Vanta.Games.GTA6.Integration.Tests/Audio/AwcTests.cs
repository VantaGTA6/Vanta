#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Concentus;
using Concentus.Enums;
using Vanta.Games.GTA6.Integration.Audio;
using Vanta.Games.GTA6.Integration.Names;
using Xunit;

namespace Vanta.Games.GTA6.Integration.Tests.Audio;

/// <summary>Synthetic AWC banks (no game files): the Opus packets are encoded here with Concentus.</summary>
public class AwcTests
{
    /// <summary>Builds a bank: header, optional first-chunk table, stream entries, chunk records, then the chunk bodies 16-aligned.</summary>
    internal static byte[] BuildBank(IReadOnlyList<(uint Id, List<(byte Kind, byte[] Body)> Chunks)> streams, bool firstChunkTable = false)
    {
        uint flags = 0xFF00_0001 | (firstChunkTable ? 0x0001_0000u : 0);
        int n = streams.Count, total = streams.Sum(s => s.Chunks.Count);
        int hl = 16 + (firstChunkTable ? 2 * n : 0) + 4 * n + 8 * total;
        var body = new MemoryStream();
        var records = new List<ulong>();
        int at = (hl + 15) & ~15;
        foreach (var s in streams)
            foreach (var (kind, b) in s.Chunks)
            {
                records.Add(((ulong)kind << 56) | ((ulong)b.Length << 28) | (uint)at);
                body.Write(b);
                int pad = ((b.Length + 15) & ~15) - b.Length;
                body.Write(new byte[pad]);
                at += b.Length + pad;
            }
        var o = new MemoryStream();
        var w = new BinaryWriter(o);
        w.Write(AwcBank.Magic);
        w.Write(flags);
        w.Write(n);
        w.Write(hl);
        if (firstChunkTable)
        {
            int acc = 0;
            foreach (var s in streams) { w.Write((ushort)acc); acc += s.Chunks.Count; }
        }
        foreach (var s in streams) w.Write((s.Id & 0x1FFF_FFFF) | ((uint)s.Chunks.Count << 29));
        foreach (var r in records) w.Write(r);
        w.Write(new byte[((hl + 15) & ~15) - hl]);
        w.Write(body.ToArray());
        w.Flush();
        return o.ToArray();
    }

    /// <summary>32-byte format chunk: samples, rate, codec at 0x1C, channel count at 0x1D.</summary>
    internal static byte[] Format(uint samples, int rate, byte codec, int channels)
    {
        var b = new byte[32];
        BitConverter.GetBytes(samples).CopyTo(b, 0);
        BitConverter.GetBytes((ushort)rate).CopyTo(b, 8);
        b[0x1C] = codec;
        b[0x1D] = (byte)channels;
        return b;
    }

    /// <summary>Opus packets of <paramref name="frames"/> frames of a sine at 48 kHz (20 ms packets).</summary>
    internal static List<byte[]> EncodeSine(int frames, int channels, double hz)
    {
        OpusCodecFactory.AttemptToUseNativeLibrary = false;
        var enc = OpusCodecFactory.CreateEncoder(48000, channels, OpusApplication.OPUS_APPLICATION_AUDIO);
        enc.Bitrate = 64000 * channels;
        var outp = new List<byte[]>();
        var pcm = new short[960 * channels];
        var buf = new byte[1275];
        for (int f0 = 0; f0 < frames + 960; f0 += 960) // one extra packet covers the decoder pre-skip
        {
            for (int i = 0; i < 960; i++)
                for (int c = 0; c < channels; c++)
                    pcm[i * channels + c] = (short)(12000 * Math.Sin(2 * Math.PI * hz * (f0 + i) / 48000.0));
            int n = enc.Encode(pcm, 960, buf, buf.Length);
            outp.Add(buf.AsSpan(0, n).ToArray());
        }
        return outp;
    }

    /// <summary>Packs packets into 2 KiB blocks of [u16 length][packet] records, zero padded.</summary>
    internal static byte[] Blocks(IEnumerable<byte[]> packets)
    {
        var o = new List<byte>();
        int used = 0;
        foreach (var p in packets)
        {
            if (used + 2 + p.Length > AwcBank.Block)
            {
                o.AddRange(new byte[AwcBank.Block - used]);
                used = 0;
            }
            o.AddRange(BitConverter.GetBytes((ushort)p.Length));
            o.AddRange(p);
            used += 2 + p.Length;
        }
        if (used > 0) o.AddRange(new byte[AwcBank.Block - used]);
        return o.ToArray();
    }

    static int ZeroCrossings(short[] s, int channels)
    {
        int n = 0;
        for (int i = channels; i < s.Length; i += channels)
            if ((s[i - channels] < 0) != (s[i] < 0)) n++;
        return n;
    }

    [Fact]
    public void OpusStream_ParsesDecodesAndExports()
    {
        const int frames = 48000 / 2; // 0.5 s
        var packets = EncodeSine(frames, 1, 440);
        byte[] bank = BuildBank(new[]
        {
            (0x0123_4567u, new List<(byte, byte[])> { (AwcBank.ChFormat, Format(frames, 32000, AwcBank.CodecOpus, 1)), (AwcBank.ChData, Blocks(packets)) }),
        }, firstChunkTable: true);
        var awc = AwcBank.Parse(bank);
        var s = Assert.Single(awc.Streams);
        Assert.Equal(0x0123_4567u, s.Id);
        Assert.Equal(AwcLayout.Opus, s.Layout);
        Assert.Equal(1, s.Channels);
        Assert.Equal(packets.Count, awc.Packets(s).Count);
        Assert.True(packets.Zip(awc.Packets(s)).All(p => p.First.AsSpan().SequenceEqual(p.Second)));

        var audio = Assert.Single(AwcAudio.FromBank(awc));
        Assert.True(audio.CanPlay);
        Assert.Null(audio.Unsupported);
        var pcm = audio.DecodePcm()!;
        Assert.Equal(48000, pcm.Rate);
        Assert.Equal(frames, pcm.Frames);
        // a 440 Hz sine crosses zero 880 times a second
        int zc = ZeroCrossings(pcm.Samples[4800..], 1);
        Assert.InRange(zc, 0.4 * 880 * 0.95, 0.4 * 880 * 1.05);
        Assert.True(pcm.Samples.Max(v => Math.Abs((int)v)) > 6000);

        var wav = audio.Export("wav")!;
        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(44 + frames * 2, wav.Length);
        Assert.Equal(48000, BitConverter.ToInt32(wav, 24));
        Assert.Equal(new[] { "wav", "ogg" }, audio.ExportFormats);
    }

    [Fact]
    public void OggOpus_PagesHaveValidCrcAndEndGranule()
    {
        const int frames = 9600;
        var packets = EncodeSine(frames, 2, 300);
        var ogg = AwcCodec.OggOpus(packets, frames, "vanta test");
        var pages = new List<(byte Flags, ulong Granule, byte[] Body)>();
        int p = 0;
        while (p < ogg.Length)
        {
            Assert.Equal("OggS", Encoding.ASCII.GetString(ogg, p, 4));
            int segs = ogg[p + 26];
            int len = 0;
            for (int i = 0; i < segs; i++) len += ogg[p + 27 + i];
            int size = 27 + segs + len;
            var page = ogg.AsSpan(p, size).ToArray();
            uint crc = BitConverter.ToUInt32(page, 22);
            Array.Clear(page, 22, 4);
            Assert.Equal(OggCrcReference(page), crc);
            pages.Add((ogg[p + 5], BitConverter.ToUInt64(ogg, p + 6), ogg.AsSpan(p + 27 + segs, len).ToArray()));
            p += size;
        }
        Assert.Equal(packets.Count + 2, pages.Count);
        Assert.Equal("OpusHead", Encoding.ASCII.GetString(pages[0].Body, 0, 8));
        Assert.Equal(2, pages[0].Body[9]);
        Assert.Equal(AwcCodec.PreSkip, BitConverter.ToUInt16(pages[0].Body, 10));
        Assert.Equal(0x02, pages[0].Flags);
        Assert.Equal("OpusTags", Encoding.ASCII.GetString(pages[1].Body, 0, 8));
        Assert.Equal(0x04, pages[^1].Flags);
        Assert.Equal((ulong)(AwcCodec.PreSkip + frames), pages[^1].Granule);
        Assert.Equal(packets[3], pages[5].Body);
    }

    /// <summary>Independent bitwise CRC-32 (poly 0x04C11DB7, init 0, no reflection) for the Ogg check.</summary>
    static uint OggCrcReference(byte[] data)
    {
        uint crc = 0;
        foreach (byte b in data)
            for (int i = 7; i >= 0; i--)
            {
                bool bit = (((crc >> 31) ^ (uint)(b >> i)) & 1) != 0;
                crc <<= 1;
                if (bit) crc ^= 0x04C11DB7;
            }
        return crc;
    }

    [Fact]
    public void NameTag_GivesVerifiedNameAndTeachesTheCache()
    {
        const string name = "vanta_synthetic_wave_07";
        uint full = NameHash.Joaat(name);
        uint id = full & 0x1FFF_FFFF;
        var tag = new List<byte>();
        tag.AddRange(Encoding.ASCII.GetBytes("RSC8\x01\x00\x00\x00other_word\x00\x00"));
        tag.AddRange(Encoding.ASCII.GetBytes(name + "\0\0"));
        tag.AddRange(BitConverter.GetBytes(full));
        byte[] bank = BuildBank(new[]
        {
            (id, new List<(byte, byte[])> { (AwcBank.ChNameTag, tag.ToArray()), (AwcBank.ChFormat, Format(4, 22050, AwcBank.CodecPcm16, 1)), (AwcBank.ChData, new byte[8]) }),
            (0x0bad_cafeu, new List<(byte, byte[])> { (AwcBank.ChFormat, Format(0, 0, AwcBank.CodecOpus, 1)) }),
        });
        var awc = AwcBank.Parse(bank);
        Assert.Equal(name, awc.Streams[0].Name);
        Assert.Null(awc.Streams[1].Name);
        Assert.Equal(AwcLayout.None, awc.Streams[1].Layout);
        // no full hash next to the name: not accepted
        Assert.Null(AwcBank.EmbeddedName(Encoding.ASCII.GetBytes(name + "\0"), id));

        var cache = new LocalNameCache(Path.Combine(Path.GetTempPath(), "vanta_awc_test_" + Guid.NewGuid().ToString("N") + ".json"));
        Assert.Equal(1, cache.LearnAudio(awc));
        Assert.Equal(name, cache.Lookup(full));
        Assert.Equal(LocalNameCache.EvidenceVerified, cache.Names.Single().Evidence);
        // streams without data are not listed as sounds
        Assert.Single(AwcAudio.FromBank(awc));
    }

    [Fact]
    public void Pcm16_ExportsBitExactAndDecodes()
    {
        var samples = new short[] { 0, 1000, -1000, short.MaxValue, short.MinValue, 7 };
        var data = new byte[samples.Length * 2 + 4]; // trailing padding is cut by the sample count
        Buffer.BlockCopy(samples, 0, data, 0, samples.Length * 2);
        var awc = AwcBank.Parse(BuildBank(new[]
        {
            (7u, new List<(byte, byte[])> { (AwcBank.ChFormat, Format((uint)samples.Length, 22050, AwcBank.CodecPcm16, 1)), (AwcBank.ChData, data) }),
        }));
        var audio = Assert.Single(AwcAudio.FromBank(awc));
        Assert.True(audio.CanPlay);
        Assert.Equal(new[] { "wav" }, audio.ExportFormats);
        var wav = audio.Export("wav")!;
        Assert.Equal(44 + samples.Length * 2, wav.Length);
        Assert.Equal(22050, BitConverter.ToInt32(wav, 24));
        Assert.True(wav.AsSpan(44).SequenceEqual(data.AsSpan(0, samples.Length * 2)));
        Assert.Equal(samples, audio.DecodePcm()!.Samples);
    }

    [Fact]
    public void PcmFloat_WavHasFactChunk()
    {
        var data = new byte[16];
        BitConverter.GetBytes(0.5f).CopyTo(data, 0);
        BitConverter.GetBytes(-0.25f).CopyTo(data, 4);
        var awc = AwcBank.Parse(BuildBank(new[]
        {
            (8u, new List<(byte, byte[])> { (AwcBank.ChFormat, Format(2, 44100, AwcBank.CodecPcmFloat, 1)), (AwcBank.ChData, data) }),
        }));
        var audio = Assert.Single(AwcAudio.FromBank(awc));
        var wav = audio.Export("wav")!;
        Assert.Equal(3, BitConverter.ToUInt16(wav, 20));
        Assert.Equal("fact", Encoding.ASCII.GetString(wav, 38, 4));
        Assert.Equal(new short[] { 16384, -8192 }, audio.DecodePcm()!.Samples);
    }

    [Fact]
    public void Xma2_IsListedHonestlyAndRemuxed()
    {
        var data = new byte[AwcBank.Xma2Packet * 2];
        data[0] = 3 << 2; // 3 frames start in packet 0
        data[AwcBank.Xma2Packet] = 1 << 2;
        var awc = AwcBank.Parse(BuildBank(new[]
        {
            (9u, new List<(byte, byte[])> { (AwcBank.ChFormat, Format(1500, 48000, AwcBank.CodecXma2, 2)), (AwcBank.ChData, data) }),
            (10u, new List<(byte, byte[])> { (AwcBank.ChFormat, Format(10, 48000, 0x42, 1)), (AwcBank.ChData, new byte[32]) }),
        }));
        var list = AwcAudio.FromBank(awc);
        var xma = list[0];
        Assert.False(xma.CanPlay);
        Assert.Contains("XMA2", xma.Unsupported);
        Assert.Null(xma.Decode());
        Assert.Equal(new[] { "xma", "bin" }, xma.ExportFormats);
        var riff = xma.Export("xma")!;
        Assert.Equal(0x0166, BitConverter.ToUInt16(riff, 20));
        Assert.Equal(4u * 512, BitConverter.ToUInt32(riff, 44)); // SamplesEncoded
        Assert.Equal(1500u, BitConverter.ToUInt32(riff, 56)); // PlayLength
        Assert.True(riff.AsSpan(riff.Length - data.Length).SequenceEqual(data));

        var other = list[1];
        Assert.Equal(AwcLayout.Other, other.Layout);
        Assert.False(other.CanPlay);
        Assert.Contains("0x42", other.Unsupported);
        Assert.Equal(new[] { "bin" }, other.ExportFormats);
        Assert.Equal(32, other.Export("bin")!.Length);
        Assert.Null(other.Export("wav"));
    }

    [Fact]
    public void MusicStream_SplitsStemsAndDropsPreRoll()
    {
        const int bsize = 0x4000;
        var a = EncodeSine(960 * 8, 1, 200);
        var b = EncodeSine(960 * 8, 2, 500);
        // block 0: stem A packets 0-4, stem B 0-4; block 1: stem A repeats packet 4 as pre-roll (skip 960), then 5-8
        byte[] MusicBlock(List<byte[]> pa, int skipA, List<byte[]> pb, int skipB)
        {
            var ba = Blocks(pa);
            var bb = Blocks(pb);
            var blk = new byte[bsize];
            int ca = ba.Length / AwcBank.Block, cb = bb.Length / AwcBank.Block;
            void Hdr(int c, int count, int skip)
            {
                BitConverter.GetBytes(-1).CopyTo(blk, 24 * c);
                BitConverter.GetBytes(count).CopyTo(blk, 24 * c + 4);
                BitConverter.GetBytes(skip).CopyTo(blk, 24 * c + 8);
            }
            Hdr(0, ca, skipA);
            Hdr(1, cb, skipB);
            int hdr = (48 + 4 * (ca + cb) + AwcBank.Block - 1) / AwcBank.Block * AwcBank.Block;
            ba.CopyTo(blk, hdr);
            bb.CopyTo(blk, hdr + ba.Length);
            return blk;
        }
        var data = MusicBlock(a.Take(5).ToList(), 0, b.Take(5).ToList(), 0)
            .Concat(MusicBlock(a.Skip(4).ToList(), 960, b.Skip(5).ToList(), 0)).ToArray();
        var sf = new byte[12 + 32];
        BitConverter.GetBytes(2).CopyTo(sf, 0);
        BitConverter.GetBytes(bsize).CopyTo(sf, 4);
        BitConverter.GetBytes(2).CopyTo(sf, 8);
        void Ch(int c, uint id, uint samples) { BitConverter.GetBytes(id).CopyTo(sf, 12 + 16 * c); BitConverter.GetBytes(samples).CopyTo(sf, 16 + 16 * c); BitConverter.GetBytes((ushort)48000).CopyTo(sf, 22 + 16 * c); sf[24 + 16 * c] = AwcBank.CodecOpus; }
        Ch(0, 0xaaaa, 960 * 8);
        Ch(1, 0xbbbb, 960 * 8 * 2); // stereo stem counts both channels
        var awc = AwcBank.Parse(BuildBank(new[]
        {
            (0x77u, new List<(byte, byte[])> { (AwcBank.ChStreamFormat, sf), (AwcBank.ChData, data) }),
        }));
        var s = Assert.Single(awc.Streams);
        Assert.Equal(AwcLayout.Music, s.Layout);
        Assert.Equal(2, s.Channels);
        var stems = awc.MusicChannels(s);
        Assert.Equal(a.Count, stems[0].Packets.Count);
        Assert.True(a.Zip(stems[0].Packets).All(p => p.First.AsSpan().SequenceEqual(p.Second)));
        Assert.Equal(b.Count, stems[1].Packets.Count);
        Assert.Equal(960u * 8, stems[1].Frames);

        var sounds = AwcAudio.FromBank(awc);
        Assert.Equal(2, sounds.Count);
        Assert.Equal(2, sounds[1].Channels);
        var pcm = sounds[1].DecodePcm()!;
        Assert.Equal(2, pcm.Channels);
        Assert.Equal(960 * 8, pcm.Frames);
        Assert.NotNull(sounds[0].Export("ogg"));
    }

    [Fact]
    public void Parse_RejectsDamagedHeaders()
    {
        var ok = BuildBank(new[] { (1u, new List<(byte, byte[])> { (AwcBank.ChData, new byte[16]) }) });
        AwcBank.Parse(ok);
        Assert.False(AwcBank.IsAwc(new byte[] { 1, 2, 3 }));
        var badFlags = (byte[])ok.Clone();
        badFlags[7] = 0;
        Assert.Throws<InvalidDataException>(() => AwcBank.Parse(badFlags));
        var badLen = (byte[])ok.Clone();
        BitConverter.GetBytes(BitConverter.ToInt32(ok, 12) + 8).CopyTo(badLen, 12);
        Assert.Throws<InvalidDataException>(() => AwcBank.Parse(badLen));
        var past = (byte[])ok.Clone();
        Array.Resize(ref past, past.Length - 8); // data chunk runs past the end
        Assert.Throws<InvalidDataException>(() => AwcBank.Parse(past));
    }

    [Fact]
    public void PacketSamples_FollowsTheTocByte()
    {
        Assert.Equal(960, AwcBank.PacketSamples(new byte[] { 0xF8, 0 }));      // CELT FB 20 ms
        Assert.Equal(960, AwcBank.PacketSamples(new byte[] { 0x78, 0 }));      // hybrid FB 20 ms
        Assert.Equal(3 * 2880, AwcBank.PacketSamples(new byte[] { 0x1B, 3 })); // SILK 60 ms, code 3, 3 frames
        Assert.Equal(2 * 480, AwcBank.PacketSamples(new byte[] { 0xF1 }));     // CELT 10 ms, code 1
        Assert.Equal(0, AwcBank.PacketSamples(Array.Empty<byte>()));
    }

    [Fact]
    public void Waveform_PeaksCoverTheSignal()
    {
        var s = new Vanta.Core.Engine.AudioSamples { Channels = 1, SampleRate = 8000, Samples = new short[] { 0, 16384, -16384, 0, 0, 0, 0, 32767 } };
        var p = s.Peaks(2);
        Assert.Equal((-0.5f, 0.5f), p[0]);
        Assert.Equal(0f, p[1].Min);
        Assert.True(p[1].Max > 0.99f);
        Assert.Equal(44 + 16, s.ToWav().Length);
    }
}
