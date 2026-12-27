using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using Vanta.Core.Engine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Vanta.Games.GTA6.Integration.Tests")]

namespace Vanta.Forms.Explorer;

/// <summary>
/// Sound that follows a picture: it is always at the second <c>clock</c> gives, silent while the picture stands still and as
/// fast as the picture. Plays on the default output of Windows, from its own thread.
/// </summary>
public sealed class SyncedSound : IDisposable
{
	/// <summary>Where the picture is, whether it moves and how fast.</summary>
	public readonly record struct Clock(double Time, bool Playing, float Speed);

	const int Buffers = 4, BufferFrames = 1920; // 40 ms at 48 kHz
	const double Late = 0.2;

	private readonly AudioSamples samples;
	private readonly Func<Clock> clock;
	private readonly Thread thread;
	private readonly AutoResetEvent ready = new(false);
	private readonly IntPtr device;
	private volatile bool stop;
	private double position = double.NaN, lastTime = double.NaN;
	private int still;

	public volatile bool Muted;

	/// <summary>Starts playing. Throws <see cref="Win32Exception"/> when Windows has no sound output.</summary>
	public SyncedSound(AudioSamples samples, Func<Clock> clock) : this(samples, clock, true) { }

	internal SyncedSound(AudioSamples samples, Func<Clock> clock, bool play)
	{
		this.samples = samples;
		this.clock = clock;
		if (!play) return;
		var format = new WaveFormat { Tag = 1, Channels = 2, Rate = samples.SampleRate, BytesPerSecond = samples.SampleRate * 4, Align = 4, Bits = 16 };
		int error = waveOutOpen(out device, -1, ref format, ready.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000);
		if (error != 0) { ready.Dispose(); throw new Win32Exception(error, "Windows has no sound output to play on."); }
		thread = new Thread(Run) { IsBackground = true, Name = "Scene sound" };
		thread.Start();
	}

	private void Run()
	{
		int bytes = BufferFrames * 4, size = Marshal.SizeOf<WaveHeader>();
		var data = new IntPtr[Buffers];
		var headers = new IntPtr[Buffers];
		var chunk = new short[BufferFrames * 2];
		try
		{
			for (int i = 0; i < Buffers; i++)
			{
				data[i] = Marshal.AllocHGlobal(bytes);
				headers[i] = Marshal.AllocHGlobal(size);
				Marshal.StructureToPtr(new WaveHeader { Data = data[i], Length = bytes, Flags = 0 }, headers[i], false);
				waveOutPrepareHeader(device, headers[i], size);
			}
			var queued = new bool[Buffers];
			while (!stop)
			{
				for (int i = 0; i < Buffers && !stop; i++)
				{
					if (queued[i] && (Marshal.PtrToStructure<WaveHeader>(headers[i]).Flags & 1) == 0) continue; // still playing
					Fill(chunk);
					Marshal.Copy(chunk, 0, data[i], chunk.Length);
					queued[i] = waveOutWrite(device, headers[i], size) == 0;
				}
				ready.WaitOne(100);
			}
		}
		finally
		{
			waveOutReset(device);
			for (int i = 0; i < Buffers; i++)
			{
				if (headers[i] != IntPtr.Zero) { waveOutUnprepareHeader(device, headers[i], size); Marshal.FreeHGlobal(headers[i]); }
				if (data[i] != IntPtr.Zero) Marshal.FreeHGlobal(data[i]);
			}
			waveOutClose(device);
			ready.Dispose();
		}
	}

	/// <summary>The next stretch of sound, heard when the buffers before it have played.</summary>
	internal void Fill(short[] chunk)
	{
		Array.Clear(chunk);
		var now = clock();
		still = now.Time == lastTime ? still + 1 : 0;
		lastTime = now.Time;
		// a picture that stopped (paused, hidden, loading) has no sound; a slow one still has
		if (!now.Playing || Muted || still > 5 || !(now.Speed > 0f)) { position = double.NaN; return; }
		int channels = samples.Channels, frames = samples.Frames;
		double due = (now.Time + (Buffers - 1) * BufferFrames / (double)samples.SampleRate * now.Speed) * samples.SampleRate;
		bool jump = double.IsNaN(position) || Math.Abs(position - due) > Late * samples.SampleRate * Math.Max(1f, now.Speed);
		if (jump) position = due;
		for (int i = 0; i < chunk.Length / 2; i++, position += now.Speed)
		{
			int at = (int)position;
			if (at < 0 || at + 1 >= frames) continue;
			float part = (float)(position - at), gain = jump && i < 240 ? i / 240f : 1f;
			for (int c = 0; c < 2; c++)
			{
				int from = at * channels + Math.Min(c, channels - 1);
				chunk[2 * i + c] = (short)((samples.Samples[from] * (1f - part) + samples.Samples[from + channels] * part) * gain);
			}
		}
	}

	public void Dispose()
	{
		stop = true;
		if (thread is { IsAlive: true }) try { ready.Set(); } catch (ObjectDisposedException) { }
	}

	[StructLayout(LayoutKind.Sequential, Pack = 2)]
	private struct WaveFormat { public short Tag, Channels; public int Rate, BytesPerSecond; public short Align, Bits, Extra; }

	[StructLayout(LayoutKind.Sequential)]
	private struct WaveHeader { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }

	[DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr device, int id, ref WaveFormat format, IntPtr callback, IntPtr instance, int flags);
	[DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
	[DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
	[DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr device, IntPtr header, int size);
	[DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr device);
	[DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr device);
}
