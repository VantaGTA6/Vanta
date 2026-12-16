using System.Collections.Generic;

namespace Vanta.Core.Utilities;

public class ChangeDetector<T>
{
	public HashSet<T> Previous = new HashSet<T>();

	public HashSet<T> Current = new HashSet<T>();

	public void Add(T item)
	{
		Current.Add(item);
	}

	public bool CheckForChangesAndReset()
	{
		bool result = false;
		if (Previous.Count != Current.Count)
		{
			result = true;
		}
		else if (Current.Count > 0)
		{
			foreach (T item in Current)
			{
				if (!Previous.Contains(item))
				{
					result = true;
					break;
				}
			}
		}
		HashSet<T> previous = Previous;
		Previous = Current;
		Current = previous;
		Current.Clear();
		return result;
	}

	public void Clear()
	{
		Previous.Clear();
		Current.Clear();
	}
}
