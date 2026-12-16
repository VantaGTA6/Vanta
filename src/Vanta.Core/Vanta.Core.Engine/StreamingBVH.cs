using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Core.Engine;

public class StreamingBVH
{
	public StreamingBVHNode RootNode;

	public bool NeedsRebuild = true;

	public int SplitThreshold = 10;

	public HashSet<StreamingBVHItem> SourceItems = new HashSet<StreamingBVHItem>();

	public HashSet<StreamingBVHItem> StreamItems = new HashSet<StreamingBVHItem>();

	public void Add(IEnumerable<StreamingBVHItem> items)
	{
		foreach (StreamingBVHItem item in items)
		{
			SourceItems.Add(item);
		}
		NeedsRebuild = true;
	}

	public void Add(StreamingBVHItem item)
	{
		SourceItems.Add(item);
		NeedsRebuild = true;
	}

	public void Remove(StreamingBVHItem item)
	{
		SourceItems.Remove(item);
		NeedsRebuild = true;
	}

	public void Build()
	{
		RootNode = new StreamingBVHNode();
		RootNode.Owner = this;
		foreach (StreamingBVHItem sourceItem in SourceItems)
		{
			RootNode.Add(sourceItem);
		}
		RootNode.TrySplit(SplitThreshold);
	}

	public void BeginIteration()
	{
		StreamItems.Clear();
		if (NeedsRebuild)
		{
			Build();
			NeedsRebuild = false;
		}
	}

	public void AddStreamPosition(Vector3 p)
	{
		if (RootNode != null)
		{
			RootNode.GetItems(in p, StreamItems);
		}
	}
}
