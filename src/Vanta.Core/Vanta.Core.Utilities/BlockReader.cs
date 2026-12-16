using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Vanta.Core.Utilities;

public class BlockReader : BufferReader
{
	public Dictionary<ulong, object> BlockPool = new Dictionary<ulong, object>();

	public T[] ReadArray<T>(uint count, bool usepool = true) where T : unmanaged
	{
		if (Position == 0L)
		{
			return null;
		}
		if (usepool && BlockPool.TryGetValue(Position, out var value))
		{
			if (value is T[] result)
			{
				Position += (ulong)(count * Marshal.SizeOf<T>());
				return result;
			}
			usepool = false;
		}
		T[] array = BufferUtil.ReadArray<T>(Data, GetDataOffset(), (int)count);
		if (usepool)
		{
			BlockPool[Position] = array;
		}
		Position += (ulong)(count * Marshal.SizeOf<T>());
		return array;
	}

	public T[] ReadArray<T>(uint count, ulong position) where T : unmanaged
	{
		if (position == 0L)
		{
			return null;
		}
		ulong position2 = Position;
		Position = position;
		T[] result = ReadArray<T>(count);
		Position = position2;
		return result;
	}

	public ulong GuessBlockLength(ulong ptr)
	{
		ulong num = ulong.MaxValue;
		foreach (KeyValuePair<ulong, object> item in BlockPool)
		{
			ulong key = item.Key;
			if (key > ptr)
			{
				ulong num2 = key - ptr;
				if (num2 < num)
				{
					num = num2;
				}
			}
		}
		return num;
	}
}
