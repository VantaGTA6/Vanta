using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public abstract class RenderableCacheLookup
{
	public Renderer Renderer;

	public Device Device;

	public long CacheLimit;

	public long CacheUse;

	public double CacheTime;

	public int LoadedCount;

	protected double LastFrameTime;

	public abstract int QueueLength { get; }

	public abstract int CurrentLoadedCount { get; }

	public abstract int CurrentCacheCount { get; }

	public abstract void Clear();

	public abstract int LoadProc(Device device, int maxitemsperloop);

	public abstract void UnloadProc();

	public abstract void RenderThreadSync(double currentTime);
}
public class RenderableCacheLookup<TKey, TVal> : RenderableCacheLookup where TVal : Renderable<TKey>, new()
{
	private ConcurrentQueue<TVal> ItemsToLoad = new ConcurrentQueue<TVal>();

	private ConcurrentQueue<TVal> ItemsToUnload = new ConcurrentQueue<TVal>();

	private ConcurrentQueue<TVal> PreloadedItems = new ConcurrentQueue<TVal>();
	// Content worker reports items that did not fit. Only the render owner
	// removes expired, unqueued dictionary entries; they never reached LoadedItems.
	private ConcurrentQueue<TVal> ItemsRejectedByBudget = new();
	private HashSet<TVal> BudgetRejected = new(ReferenceEqualityComparer.Instance);

	private LinkedList<TVal> LoadedItems = new LinkedList<TVal>();

	public Dictionary<TKey, TVal> CacheItems = new Dictionary<TKey, TVal>();

	public int ExtraLoadedCount;

	public override int QueueLength => ItemsToLoad.Count;

	public override int CurrentLoadedCount => LoadedItems.Count + ExtraLoadedCount;

	public override int CurrentCacheCount => CacheItems.Count;

	public RenderableCacheLookup(long limit, double time, Renderer renderer)
	{
		CacheLimit = limit;
		CacheTime = time;
		Renderer = renderer;
	}

	public override void Clear()
	{
		// A device reset can occur between worker/render sync phases. Uploaded
		// items in either transfer queue are not necessarily in LoadedItems.
		var items = new HashSet<TVal>(CacheItems.Values, ReferenceEqualityComparer.Instance);
		items.UnionWith(LoadedItems);
		items.UnionWith(PreloadedItems);
		items.UnionWith(ItemsToUnload);
		items.UnionWith(ItemsToLoad);
		ItemsToLoad = new ConcurrentQueue<TVal>();
		PreloadedItems = new ConcurrentQueue<TVal>();
		foreach (TVal item in items)
		{
			if (item.IsLoaded)
			{
				item.IsLoaded = false;
				item.Unload();
			}
			item.LoadQueued = false;
		}
		LoadedItems.Clear();
		CacheItems.Clear();
		ItemsRejectedByBudget = new ConcurrentQueue<TVal>();
		BudgetRejected.Clear();
		ItemsToUnload = new ConcurrentQueue<TVal>();
		CacheUse = 0L;
	}

	public override int LoadProc(Device device, int maxitemsperloop)
	{
		Device = device;
		LoadedCount = 0;
		TVal result;
		while (ItemsToLoad.TryDequeue(out result))
		{
			if (result.IsLoaded)
			{
				continue;
			}
			LoadedCount++;
			if (CacheLimit - Interlocked.Read(in CacheUse) >= result.DataSize)
			{
				try
				{
					result.Load(device);
					result.IsLoaded = true;
					LoadedItems.AddLast(result);
					Interlocked.Add(ref CacheUse, result.DataSize);
				}
				catch
				{
				}
			}
			else
			{
				result.LoadQueued = false;
				ItemsRejectedByBudget.Enqueue(result);
			}
			if (LoadedCount >= maxitemsperloop)
			{
				break;
			}
		}
		while (PreloadedItems.TryDequeue(out result))
		{
			LoadedItems.AddLast(result);
			Interlocked.Add(ref CacheUse, result.DataSize);
			result.LoadQueued = false;
		}
		return LoadedCount;
	}

	public override void UnloadProc()
	{
		LinkedListNode<TVal> linkedListNode = LoadedItems.First;
		while (linkedListNode != null)
		{
			if (LastFrameTime - linkedListNode.Value.LastUseTime > CacheTime)
			{
				LinkedListNode<TVal>? next = linkedListNode.Next;
				ItemsToUnload.Enqueue(linkedListNode.Value);
				LoadedItems.Remove(linkedListNode);
				linkedListNode = next;
			}
			else
			{
				linkedListNode = linkedListNode.Next;
			}
		}
	}

	public override void RenderThreadSync(double currentTime)
	{
		LastFrameTime = currentTime;
		TVal result;
		while (ItemsToUnload.TryDequeue(out result))
		{
			if (result.Item != null && CacheItems.ContainsKey(result.Item))
			{
				CacheItems.Remove(result.Item);
			}
			result.IsLoaded = false;
			result.Unload();
			result.LoadQueued = false;
			Interlocked.Add(ref CacheUse, -result.DataSize);
		}
		while (ItemsRejectedByBudget.TryDequeue(out result))
			BudgetRejected.Add(result);
		BudgetRejected.RemoveWhere(item =>
		{
			if (item.IsLoaded)
				return true; // Normal loaded-item eviction owns it now.
			if (item.LoadQueued || currentTime - Volatile.Read(ref item.LastUseTime) <= CacheTime)
				return false; // Still in flight or requested recently.
			if (item.Item != null && CacheItems.TryGetValue(item.Item, out var cached) && ReferenceEquals(cached, item))
				CacheItems.Remove(item.Item);
			return true;
		});
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public TVal Get(TKey key)
	{
		if (key == null)
		{
			return null;
		}
		if (!CacheItems.TryGetValue(key, out var value))
		{
			value = new TVal();
			value.Renderer = Renderer;
			value.Init(key);
			CacheItems.Add(key, value);
		}
		double num = Interlocked.Exchange(ref value.LastUseTime, LastFrameTime);
		value.RefreshReferences = num != LastFrameTime;
		if (!value.IsLoaded && !value.LoadQueued)
		{
			value.LoadQueued = true;
			ItemsToLoad.Enqueue(value);
		}
		return value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public TVal GetImmediate(TKey key)
	{
		if (key == null)
		{
			return null;
		}
		if (!CacheItems.TryGetValue(key, out var value))
		{
			value = new TVal();
			value.Renderer = Renderer;
			value.Init(key);
			CacheItems.Add(key, value);
		}
		double num = Interlocked.Exchange(ref value.LastUseTime, LastFrameTime);
		value.RefreshReferences = num != LastFrameTime;
		if (!value.IsLoaded && !value.LoadQueued)
		{
			value.Load(Device);
			value.IsLoaded = true;
			value.LoadQueued = true;
			PreloadedItems.Enqueue(value);
		}
		return value;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateImmediate(TVal item)
	{
		Interlocked.Add(ref CacheUse, -item.DataSize);
		item.IsLoaded = false;
		item.Unload();
		item.Init(item.Item);
		item.Load(Device);
		item.IsLoaded = true;
		Interlocked.Add(ref CacheUse, item.DataSize);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void AdjustCacheUseSize(long delta)
	{
		Interlocked.Add(ref CacheUse, delta);
	}
}
