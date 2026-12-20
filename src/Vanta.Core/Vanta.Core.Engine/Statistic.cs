using System.Diagnostics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class Statistic
{
	public string Name;

	public StatisticType Type;

	private Stopwatch Timer = new Stopwatch();

	public double Elapsed;

	public long TotalBytes;

	private int Counter;

	public int CounterValue;

	/// <summary>Counter accumulated so far in the current frame (before the next <see cref="NewFrame"/>).</summary>
	public int FrameCounter => Counter;

	public Statistic(string name, StatisticType type)
	{
		Name = name;
		Type = type;
	}

	public void RestartTimer()
	{
		Elapsed = Timer.Elapsed.TotalSeconds;
		Timer.Restart();
	}

	public void StartTimer()
	{
		Timer.Restart();
	}

	public void StopTimer()
	{
		Timer.Stop();
		Elapsed = Timer.Elapsed.TotalSeconds;
	}

	public void AddBytes(long bytes)
	{
		TotalBytes += bytes;
	}

	public void SubBytes(long bytes)
	{
		TotalBytes -= bytes;
	}

	public void SetBytes(long bytes)
	{
		TotalBytes = bytes;
	}

	public void NewFrame()
	{
		CounterValue = Counter;
		Counter = 0;
	}

	public void IncrementCounter()
	{
		Counter++;
	}

	public void AddCounter(int n)
	{
		Counter += n;
	}

	public void SetCounter(int n)
	{
		CounterValue = n;
		Counter = 0;
	}

	public override string ToString()
	{
		switch (Type)
		{
		case StatisticType.Timer:
			if (Elapsed < 0.0001)
			{
				return (Elapsed * 1000000.0).ToString("F2") + " μs";
			}
			if (Elapsed < 0.1)
			{
				return (Elapsed * 1000.0).ToString("F2") + " ms";
			}
			return Elapsed.ToString("F2") + " s";
		case StatisticType.Memory:
			return TextUtil.GetBytesReadable(TotalBytes);
		case StatisticType.Counter:
			return CounterValue.ToString();
		default:
			return base.ToString();
		}
	}
}
