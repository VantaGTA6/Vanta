using System.Collections.Generic;
using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class RenderBucket
{
	public ShaderBucket ID;

	public Dictionary<Shader, RenderBatch> BatchDict = new Dictionary<Shader, RenderBatch>();

	public List<RenderBatch> Batches = new List<RenderBatch>();

	public bool SortBatches;

	public RenderBucket(ShaderBucket id)
	{
		ID = id;
	}

	public void Clear()
	{
		for (int i = 0; i < Batches.Count; i++)
		{
			Batches[i].Clear();
		}
	}

	public RenderBatch EnsureBatch(Shader shader)
	{
		if (!BatchDict.TryGetValue(shader, out var value))
		{
			value = new RenderBatch(shader);
			if (ID == ShaderBucket.Translucency && shader is DefaultShader)
				value.Order = int.MaxValue;
			BatchDict.Add(shader, value);
			Batches.Add(value);
			if (value.Order != 0)
			{
				SortBatches = true;
			}
			if (SortBatches)
			{
				Batches.Sort((RenderBatch a, RenderBatch b) => a.Order.CompareTo(b.Order));
			}
		}
		return value;
	}

	public override string ToString()
	{
		return ID.ToString() + " (Count: " + Batches.Count + ")";
	}
}
