using System.Numerics;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Utilities;

public static class BitUtil
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsBitSet(int value, int bit)
	{
		return ((value >> bit) & 1) > 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsBitSet(uint value, int bit)
	{
		return ((value >> bit) & 1) != 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsBitSet(ulong value, int bit)
	{
		return ((value >> bit) & 1) != 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int SetBit(int value, int bit)
	{
		return value | (1 << bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint SetBit(uint value, int bit)
	{
		return value | (uint)(1 << bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong SetBit(ulong value, int bit)
	{
		return value | (ulong)(1L << bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int ClearBit(int value, int bit)
	{
		return value & ~(1 << bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint ClearBit(uint value, int bit)
	{
		return value & (uint)(~(1 << bit));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong ClearBit(ulong value, int bit)
	{
		return value & (ulong)(~(1L << bit));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int UpdateBit(int value, int bit, bool flag)
	{
		if (flag)
		{
			return SetBit(value, bit);
		}
		return ClearBit(value, bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint UpdateBit(uint value, int bit, bool flag)
	{
		if (flag)
		{
			return SetBit(value, bit);
		}
		return ClearBit(value, bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong UpdateBit(ulong value, int bit, bool flag)
	{
		if (flag)
		{
			return SetBit(value, bit);
		}
		return ClearBit(value, bit);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint RotateLeft(uint value, int count)
	{
		return (value << count) | (value >> 32 - count);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint RotateRight(uint value, int count)
	{
		return (value >> count) | (value << 32 - count);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int FindHighestBit(uint value)
	{
		int num = BitOperations.LeadingZeroCount(value);
		return 31 - num;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int FindHighestBit(ulong value)
	{
		int num = BitOperations.LeadingZeroCount(value);
		return 63 - num;
	}
}
