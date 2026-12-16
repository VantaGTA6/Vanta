using System;
using System.Collections.Generic;

namespace Vanta.Core.Utilities;

public class SimpleCache<TKey, TValue>
{
	public Dictionary<TKey, TValue> Current = new Dictionary<TKey, TValue>();

	public Dictionary<TKey, TValue> Previous = new Dictionary<TKey, TValue>();

	public List<TValue> Added;

	public List<TValue> Removed;

	public void Clear()
	{
		Previous.Clear();
		Current.Clear();
		Added = null;
		Removed = null;
	}

	public void BeginFrame()
	{
		Dictionary<TKey, TValue> previous = Previous;
		Previous = Current;
		Current = previous;
		Current.Clear();
	}

	public bool TryGet(in TKey key, out TValue val)
	{
		if (Current.TryGetValue(key, out val))
		{
			return true;
		}
		if (Previous.TryGetValue(key, out val))
		{
			Current[key] = val;
			return true;
		}
		return false;
	}

	public void Create(in TKey key, in TValue val)
	{
		Current[key] = val;
	}

	public TValue GetOrCreate(in TKey key, Func<TValue> createFunc)
	{
		if (Current.TryGetValue(key, out var value))
		{
			return value;
		}
		if (!Previous.TryGetValue(key, out value))
		{
			value = createFunc();
		}
		Current[key] = value;
		return value;
	}

	public void GetAddedItems(List<TValue> added)
	{
		foreach (KeyValuePair<TKey, TValue> item in Current)
		{
			if (!Previous.ContainsKey(item.Key))
			{
				added.Add(item.Value);
			}
		}
	}

	public void GetRemovedItems(List<TValue> removed)
	{
		foreach (KeyValuePair<TKey, TValue> previou in Previous)
		{
			if (!Current.ContainsKey(previou.Key))
			{
				removed.Add(previou.Value);
			}
		}
	}

	public void UpdateAddedRemoved()
	{
		if (Added == null)
		{
			Added = new List<TValue>();
		}
		if (Removed == null)
		{
			Removed = new List<TValue>();
		}
		Added.Clear();
		Removed.Clear();
		GetAddedItems(Added);
		GetRemovedItems(Removed);
	}

	public void ClearAddedRemoved()
	{
		Added?.Clear();
		Removed?.Clear();
	}

	public TValue[] GetAddedArray()
	{
		if (Added == null)
		{
			return null;
		}
		if (Added.Count == 0)
		{
			return null;
		}
		return Added.ToArray();
	}

	public TValue[] GetRemovedArray()
	{
		if (Removed == null)
		{
			return null;
		}
		if (Removed.Count == 0)
		{
			return null;
		}
		return Removed.ToArray();
	}
}
