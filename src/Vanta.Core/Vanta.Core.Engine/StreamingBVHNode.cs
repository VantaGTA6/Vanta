using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class StreamingBVHNode
{
	public StreamingBVH Owner;

	public StreamingBVHNode[] Children;

	public List<StreamingBVHItem> Items;

	public BoundingBox BoundingBox = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));

	public int Depth;

	public void Add(StreamingBVHItem item)
	{
		if (Items == null)
		{
			Items = new List<StreamingBVHItem>();
		}
		BoundingBox streamingBox = item.StreamingBox;
		BoundingBox.Minimum = Vector3.Min(BoundingBox.Minimum, streamingBox.Minimum);
		BoundingBox.Maximum = Vector3.Max(BoundingBox.Maximum, streamingBox.Maximum);
		Items.Add(item);
	}

	public void TrySplit(int threshold)
	{
		if (Items == null || Items.Count <= threshold)
		{
			return;
		}
		Children = new StreamingBVHNode[4];
		List<StreamingBVHItem> list = new List<StreamingBVHItem>();
		Vector3 center = BoundingBox.Center;
		Vector3 vector = (BoundingBox.Maximum - BoundingBox.Minimum) * 0.5f;
		float num = Math.Max(vector.X, vector.Y) * 0.5f;
		for (int i = 0; i < Items.Count; i++)
		{
			StreamingBVHItem streamingBVHItem = Items[i];
			BoundingBox streamingBox = streamingBVHItem.StreamingBox;
			Vector3 minimum = streamingBox.Minimum;
			Vector3 maximum = streamingBox.Maximum;
			Vector3 vector2 = (maximum + minimum) * 0.5f;
			Vector3 vector3 = (maximum - minimum) * 0.5f;
			if (Math.Max(vector3.X, vector3.Y) >= num)
			{
				list.Add(streamingBVHItem);
				continue;
			}
			int num2 = ((vector2.X > center.X) ? 1 : 0) + ((vector2.Y > center.Y) ? 2 : 0);
			StreamingBVHNode streamingBVHNode = Children[num2];
			if (streamingBVHNode == null)
			{
				streamingBVHNode = new StreamingBVHNode();
				streamingBVHNode.Owner = Owner;
				streamingBVHNode.Depth = Depth + 1;
				Children[num2] = streamingBVHNode;
			}
			streamingBVHNode.Add(streamingBVHItem);
		}
		for (int j = 0; j < 4; j++)
		{
			StreamingBVHNode streamingBVHNode2 = Children[j];
			if (streamingBVHNode2 != null && streamingBVHNode2.Items.Count != Items.Count)
			{
				streamingBVHNode2.TrySplit(threshold);
			}
		}
		Items = list;
	}

	public void GetItems(in Vector3 p, HashSet<StreamingBVHItem> items)
	{
		if (!(p.X >= BoundingBox.Minimum.X) || !(p.X <= BoundingBox.Maximum.X) || !(p.Y >= BoundingBox.Minimum.Y) || !(p.Y <= BoundingBox.Maximum.Y) || !(p.Z >= BoundingBox.Minimum.Z) || !(p.Z <= BoundingBox.Maximum.Z))
		{
			return;
		}
		if (Items != null)
		{
			for (int i = 0; i < Items.Count; i++)
			{
				StreamingBVHItem streamingBVHItem = Items[i];
				BoundingBox streamingBox = streamingBVHItem.StreamingBox;
				Vector3 minimum = streamingBox.Minimum;
				Vector3 maximum = streamingBox.Maximum;
				if (p.X >= minimum.X && p.X <= maximum.X && p.Y >= minimum.Y && p.Y <= maximum.Y && p.Z >= minimum.Z && p.Z <= maximum.Z)
				{
					items.Add(streamingBVHItem);
				}
			}
		}
		if (Children != null)
		{
			for (int j = 0; j < 4; j++)
			{
				Children[j]?.GetItems(in p, items);
			}
		}
	}
}
