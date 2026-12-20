using System;

namespace Vanta.Core.Engine;

/// <summary>
/// One playable or exportable sound of an <see cref="AudioPack"/>. Games fill the description fields and override
/// <see cref="Decode"/> and <see cref="Export"/>; the base class can neither play nor export anything.
/// </summary>
public class Audio : BaseObject
{
	/// <summary>Codec as shown to the user ("Opus", "PCM 16-bit", "XMA2" ...).</summary>
	public string Codec { get; set; } = "";

	public int Channels { get; set; }

	public int SampleRate { get; set; }

	public double Duration { get; set; }

	/// <summary>Null when the sound can be played; otherwise why it cannot (shown in the audio panel).</summary>
	public string Unsupported { get; set; }

	/// <summary>True when <see cref="Decode"/> returns samples.</summary>
	public virtual bool CanPlay => false;

	/// <summary>Decoded samples, or null.</summary>
	public virtual AudioSamples Decode() => null;

	/// <summary>File extensions <see cref="Export"/> accepts, without the dot ("wav", "ogg", "xma", "bin").</summary>
	public virtual string[] ExportFormats => Array.Empty<string>();

	/// <summary>The sound as a file of the given format, or null.</summary>
	public virtual byte[] Export(string format) => null;
}

/// <summary>Interleaved signed 16-bit samples.</summary>
public sealed class AudioSamples
{
	public int Channels { get; init; }

	public int SampleRate { get; init; }

	public short[] Samples { get; init; } = Array.Empty<short>();

	public int Frames => Channels == 0 ? 0 : Samples.Length / Channels;

	/// <summary>Waveform for drawing: per column, the (min, max) sample over all channels, scaled to -1..1.</summary>
	public (float Min, float Max)[] Peaks(int columns)
	{
		var outp = new (float, float)[Math.Max(0, columns)];
		int frames = Frames;
		if (columns <= 0 || frames == 0) return outp;
		for (int c = 0; c < columns; c++)
		{
			long a = (long)c * frames / columns, b = Math.Max(a + 1, (long)(c + 1) * frames / columns);
			short lo = short.MaxValue, hi = short.MinValue;
			for (long f = a; f < b && f < frames; f++)
				for (int ch = 0; ch < Channels; ch++)
				{
					short v = Samples[f * Channels + ch];
					if (v < lo) lo = v;
					if (v > hi) hi = v;
				}
			outp[c] = (lo / 32768f, hi / 32768f);
		}
		return outp;
	}

	/// <summary>16-bit PCM WAV of these samples.</summary>
	public byte[] ToWav()
	{
		int data = Samples.Length * 2;
		var o = new System.IO.MemoryStream(44 + data);
		var w = new System.IO.BinaryWriter(o);
		w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
		w.Write(36 + data);
		w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
		w.Write(16);
		w.Write((ushort)1);
		w.Write((ushort)Channels);
		w.Write(SampleRate);
		w.Write(SampleRate * Channels * 2);
		w.Write((ushort)(Channels * 2));
		w.Write((ushort)16);
		w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
		w.Write(data);
		foreach (short s in Samples) w.Write(s);
		w.Flush();
		return o.ToArray();
	}
}
