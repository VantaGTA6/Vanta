using System.Collections.Generic;
using Vanta.Core.Rendering;

namespace Vanta.Core.Shaders;

public class ShaderResourceCache<TKey, TVal> where TVal : ShaderResourceCacheItem
{
	private Dictionary<TKey, TVal> Cache = new Dictionary<TKey, TVal>();

	private List<TKey> Remove = new List<TKey>();

	private long Frame = -1L;

	public void BeginFrame(Renderer renderer)
	{
		if (Frame == renderer.CurrentFrame)
		{
			return;
		}
		foreach (KeyValuePair<TKey, TVal> item in Cache)
		{
			if (item.Value.LastUseFrame < Frame)
			{
				Remove.Add(item.Key);
				item.Value.Dispose();
			}
		}
		for (int i = 0; i < Remove.Count; i++)
		{
			Cache.Remove(Remove[i]);
		}
		Remove.Clear();
		Frame = renderer.CurrentFrame;
	}

	public void Dispose()
	{
		foreach (KeyValuePair<TKey, TVal> item in Cache)
		{
			item.Value.Dispose();
		}
		Cache.Clear();
	}

	public TVal TryGetItem(in TKey key)
	{
		Cache.TryGetValue(key, out var value);
		if (value != null)
		{
			value.LastUseFrame = Frame;
		}
		return value;
	}

	public void AddItem(in TKey key, in TVal item)
	{
		Cache[key] = item;
		item.LastUseFrame = Frame;
	}
}
