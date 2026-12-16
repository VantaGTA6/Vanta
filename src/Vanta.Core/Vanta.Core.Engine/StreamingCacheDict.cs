using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class StreamingCacheDict<TKey> : Dictionary<TKey, StreamingCacheEntry>
{
	private StreamingCache Cache;

	private List<TKey> RemoveOldItemsTemp = new List<TKey>();

	public StreamingCacheDict(StreamingCache cache)
	{
		Cache = cache;
	}

	public void RemoveOldItems()
	{
		long currentFrame = Cache.CurrentFrame;
		long cacheFrameCount = Cache.CacheFrameCount;
		RemoveOldItemsTemp.Clear();
		using (Enumerator enumerator = GetEnumerator())
		{
			while (enumerator.MoveNext())
			{
				KeyValuePair<TKey, StreamingCacheEntry> current = enumerator.Current;
				StreamingCacheEntry value = current.Value;
				if (!value.Pinned && currentFrame - value.LastUseFrame > cacheFrameCount)
				{
					RemoveOldItemsTemp.Add(current.Key);
				}
			}
		}
		foreach (TKey item in RemoveOldItemsTemp)
		{
			Remove(item);
		}
		RemoveOldItemsTemp.Clear();
	}

	public void SetPinned(TKey key, bool pinned)
	{
		if (TryGetValue(key, out var value))
		{
			value.Pinned = pinned;
			base[key] = value;
		}
	}
}
