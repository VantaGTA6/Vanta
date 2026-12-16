using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class StreamingSet<T>
{
	public HashSet<T> ActiveSet;

	public HashSet<T> CurrentSet;

	public HashSet<T> PreviousSet;

	public StreamingSet()
	{
		PreviousSet = new HashSet<T>();
		CurrentSet = new HashSet<T>();
		ActiveSet = CurrentSet;
	}

	public void BeginIteration()
	{
		CurrentSet = PreviousSet;
		PreviousSet = ActiveSet;
		CurrentSet.Clear();
	}

	public void EndIteration()
	{
		ActiveSet = CurrentSet;
	}

	public void Add(T item)
	{
		CurrentSet.Add(item);
	}

	public void GetAddedItems(List<T> added)
	{
		foreach (T item in CurrentSet)
		{
			if (!PreviousSet.Contains(item))
			{
				added.Add(item);
			}
		}
	}

	public void GetRemovedItems(List<T> removed)
	{
		foreach (T item in PreviousSet)
		{
			if (!CurrentSet.Contains(item))
			{
				removed.Add(item);
			}
		}
	}
}
