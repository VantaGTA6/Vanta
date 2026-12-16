using System;

namespace Vanta.Core.Utilities;

public static class ArrayUtil
{
	public static void Append<T>(ref T[] array, in T item)
	{
		if (array == null || array.Length == 0)
		{
			array = new T[1] { item };
		}
		else
		{
			int num = array.Length;
			Array.Resize(ref array, num + 1);
			array[num] = item;
		}
	}

	public static void Append<T>(ref T[] array, T[] items)
	{
		if (items != null && items.Length != 0 && (items.Length != 1 || items[0] != null))
		{
			int destinationIndex = 0;
			if (array == null)
			{
				array = new T[items.Length];
			}
			else
			{
				destinationIndex = array.Length;
				int newSize = array.Length + items.Length;
				Array.Resize(ref array, newSize);
			}
			Array.Copy(items, 0, array, destinationIndex, items.Length);
		}
	}

	public static void Insert<T>(ref T[] array, int insertAt, in T item)
	{
		if (array == null || array.Length == 0)
		{
			array = new T[1] { item };
			return;
		}
		int num = array.Length;
		Expand(ref array, num + 1);
		if (insertAt >= 0 && insertAt < num)
		{
			for (int i = insertAt; i < num; i++)
			{
				array[i + 1] = array[i];
			}
			array[insertAt] = item;
			num = insertAt;
		}
		else
		{
			array[num] = item;
		}
	}

	public static void Insert<T>(ref T[] array, int insertAt, bool duplicate)
	{
		if (array == null || array.Length == 0)
		{
			array = new T[1];
		}
		else
		{
			Insert(ref array, insertAt, (duplicate && insertAt >= 0 && insertAt < array.Length) ? array[insertAt] : default(T));
		}
	}

	public static void Remove<T>(ref T[] array, int removeAt)
	{
		if (array == null || removeAt < 0 || removeAt >= array.Length)
		{
			return;
		}
		if (array.Length <= 1)
		{
			array = null;
			return;
		}
		int num = array.Length - 1;
		for (int i = removeAt; i < num; i++)
		{
			array[i] = array[i + 1];
		}
		Array.Resize(ref array, num);
	}

	public static void Delete<T>(ref T[] array, in T item) where T : class
	{
		if (array == null || array.Length == 0)
		{
			return;
		}
		int num = 0;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] != item)
			{
				if (num != i)
				{
					array[num] = array[i];
				}
				num++;
			}
		}
		if (num == 0)
		{
			array = null;
		}
		else if (num != array.Length)
		{
			Array.Resize(ref array, num);
		}
	}

	public static void Expand<T>(ref T[] array, int newLength)
	{
		if (newLength > 0)
		{
			if (array == null)
			{
				array = new T[newLength];
			}
			else if (array.Length < newLength)
			{
				Array.Resize(ref array, newLength);
			}
		}
	}

	public static T[] Combine<T>(in T[] a, in T[] b)
	{
		int num = a?.Length ?? 0;
		int num2 = b?.Length ?? 0;
		int num3 = num + num2;
		if (num3 == 0)
		{
			return null;
		}
		T[] array = new T[num3];
		if (num > 0)
		{
			Array.Copy(a, array, num);
		}
		if (num2 > 0)
		{
			Array.Copy(b, 0, array, num, num2);
		}
		return array;
	}
}
