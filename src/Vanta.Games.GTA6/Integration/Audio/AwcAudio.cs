#nullable enable
using System;
using System.Collections.Generic;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.Integration.Audio;

/// <summary>One sound of an AWC bank for the Explorer audio panel: a plain stream, or one stem of a music stream.</summary>
public sealed class AwcAudio : Vanta.Core.Engine.Audio
{
    readonly AwcBank _bank;
    readonly AwcStream _stream;
    readonly AwcMusicChannel? _stem;

    AwcAudio(AwcBank bank, AwcStream stream, AwcMusicChannel? stem)
    {
        _bank = bank;
        _stream = stream;
        _stem = stem;
    }

    public AwcStream Stream => _stream;

    public AwcLayout Layout => _stream.Layout;

    /// <summary>The sounds of a bank: one per stream with data, one per stem of a music stream; streams without data are skipped.</summary>
    public static List<AwcAudio> FromBank(AwcBank bank)
    {
        var list = new List<AwcAudio>();
        foreach (var s in bank.Streams)
        {
            if (s.Layout == AwcLayout.None) continue;
            if (s.Layout == AwcLayout.Music)
            {
                List<AwcMusicChannel> stems;
                try { stems = bank.MusicChannels(s); }
                catch (System.IO.InvalidDataException ex)
                {
                    list.Add(new AwcAudio(bank, s, null) { Name = s.DisplayName, Codec = s.CodecName, Unsupported = ex.Message });
                    continue;
                }
                foreach (var c in stems)
                {
                    if (c.Packets.Count == 0) continue;
                    int ch = AwcBank.PacketChannels(c.Packets);
                    list.Add(new AwcAudio(bank, s, c)
                    {
                        Name = $"{s.DisplayName} / stem {c.Id:x8}",
                        Codec = "Opus (music stem)",
                        Channels = ch,
                        SampleRate = 48000,
                        Duration = c.Frames / 48000.0,
                    });
                }
                continue;
            }
            var a = new AwcAudio(bank, s, null)
            {
                Name = s.DisplayName,
                Codec = s.CodecName,
                Channels = s.Channels,
                SampleRate = s.Layout == AwcLayout.Opus ? 48000 : s.Rate,
                Duration = s.Seconds,
            };
            a.Unsupported = s.Layout switch
            {
                AwcLayout.Xma2 => "XMA2 is not decoded by Vanta: export it as .xma (lossless) and convert it with an XMA2 decoder.",
                AwcLayout.Other => $"Unknown codec id 0x{s.Codec:x2}: not decoded; export the raw data.",
                _ => null,
            };
            list.Add(a);
        }
        return list;
    }

    public override bool CanPlay => Unsupported == null && Layout is AwcLayout.Opus or AwcLayout.Music or AwcLayout.Pcm16 or AwcLayout.PcmFloat;

    /// <summary>Decoded samples, or null for formats Vanta cannot decode.</summary>
    public AwcPcm? DecodePcm() => Layout switch
    {
        _ when Unsupported != null => null,
        AwcLayout.Music when _stem != null => AwcCodec.DecodeOpus(_stem.Packets, _stem.Frames),
        AwcLayout.Opus => AwcCodec.DecodeOpus(_bank.Packets(_stream), _stream.Frames),
        AwcLayout.Pcm16 or AwcLayout.PcmFloat => AwcCodec.DecodePcm(_bank.StreamData(_stream), _stream),
        _ => null,
    };

    public override AudioSamples? Decode() =>
        DecodePcm() is { } p ? new AudioSamples { Channels = p.Channels, SampleRate = p.Rate, Samples = p.Samples } : null;

    public override string[] ExportFormats => Layout switch
    {
        AwcLayout.Opus or AwcLayout.Music when Unsupported == null => new[] { "wav", "ogg" },
        AwcLayout.Pcm16 or AwcLayout.PcmFloat => new[] { "wav" },
        AwcLayout.Xma2 => new[] { "xma", "bin" },
        _ => new[] { "bin" },
    };

    /// <summary>wav: decoded 16-bit (Opus) or bit-exact (PCM); ogg: lossless Ogg Opus remux; xma: lossless RIFF XMA2; bin: the raw data chunk.</summary>
    public override byte[]? Export(string format)
    {
        switch (format.TrimStart('.').ToLowerInvariant())
        {
            case "wav":
                if (Layout is AwcLayout.Pcm16 or AwcLayout.PcmFloat) return AwcCodec.PcmWav(_bank.StreamData(_stream), _stream);
                return DecodePcm() is { } p ? AwcCodec.Wav(p) : null;
            case "ogg":
            case "opus":
                if (Unsupported != null) return null;
                if (_stem != null) return AwcCodec.OggOpus(_stem.Packets, _stem.Frames, Name ?? "");
                return Layout == AwcLayout.Opus ? AwcCodec.OggOpus(_bank.Packets(_stream), _stream.Frames, Name ?? "") : null;
            case "xma":
                return Layout == AwcLayout.Xma2 ? AwcCodec.Xma2Riff(_bank.StreamData(_stream), _stream) : null;
            case "bin":
                return _bank.StreamData(_stream);
            default:
                return null;
        }
    }
}
