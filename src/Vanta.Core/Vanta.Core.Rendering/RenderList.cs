using System;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Rendering;

public class RenderList<T> where T : struct
{
	public T[] Items;

	public int Count;

	public int Capacity;

	public ref T this[int i] => ref Items[i];

	public RenderList()
	{
		Capacity = 50;
		Items = new T[Capacity];
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Add(in T item)
	{
		if (Count >= Capacity)
		{
			Capacity *= 2;
			Array.Resize(ref Items, Capacity);
		}
		Items[Count] = item;
		Count++;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Clear()
	{
		for (int i = 0; i < Count; i++)
		{
			Items[i] = default;
		}
		Count = 0;
	}
}
