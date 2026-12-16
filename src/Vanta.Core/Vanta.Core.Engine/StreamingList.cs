using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class StreamingList<T>
{
	public List<T> ActiveList;

	public List<T> CurrentList;

	public List<T> PreviousList;

	public StreamingList()
	{
		PreviousList = new List<T>();
		CurrentList = new List<T>();
		ActiveList = CurrentList;
	}

	public void BeginIteration()
	{
		CurrentList = PreviousList;
		PreviousList = ActiveList;
		CurrentList.Clear();
	}

	public void EndIteration()
	{
		ActiveList = CurrentList;
	}

	public void Add(T item)
	{
		CurrentList.Add(item);
	}
}
