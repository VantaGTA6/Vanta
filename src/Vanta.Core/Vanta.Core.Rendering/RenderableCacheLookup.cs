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

	/// <summary>Time of the frame before the last one: what was drawn then is most likely still on screen.</summary>
	protected double PreviousFrameTime;

	public abstract int QueueLength { get; }

	/// <summary>Bytes evicted early because use passed <see cref="EvictHighWater"/> of the limit.</summary>
	public long EvictedBytes;

	public int EvictedItems;

	/// <summary>Queued loads dropped because nothing requested them within the cache time.</summary>
	public int StaleLoadsSkipped;

	public int RejectedByBudget;

	/// <summary>Fraction of <see cref="CacheLimit"/> at which least-recently-used, farthest items are evicted.</summary>
	public static double EvictHighWater = 0.9;

	/// <summary>Eviction stops once use falls under this fraction of the limit.</summary>
	public static double EvictLowWater = 0.85;

	/// <summary>Items requested nearer than this (metres) load even above the limit: the budget decides what
	/// is kept far away, it never leaves holes next to the camera.</summary>
	public static float AlwaysLoadDistance = 150f;

	/// <summary>The limit is the eviction target; loads are refused only above this multiple of it (unless
	/// near the camera). A hard cap at the limit itself starves far LODs, so the skyline disappears.</summary>
	public static double HardLimitFactor = 1.5;

	/// <summary>Loads allowed above the limit (near the camera, or still under the hard limit).</summary>
	public int OverBudgetLoads;

	public abstract int CurrentLoadedCount { get; }

	public abstract int CurrentCacheCount { get; }

	public abstract void Clear();

	public abstract int LoadProc(Device device, int maxitemsperloop);

	public abstract void UnloadProc();

	public abstract void RenderThreadSync(double currentTime);
}
public class RenderableCacheLookup<TKey, TVal> : RenderableCacheLookup where TVal : Renderable<TKey>, new()
{
	// Nearest-first upload queue. Items may appear twice after a re-prioritisation; stale entries are skipped.
	private readonly PriorityQueue<TVal, (float Priority, long Order)> ItemsToLoad = new();
	private readonly object LoadQueueLock = new();
	private long loadOrder;

	private ConcurrentQueue<TVal> ItemsToUnload = new ConcurrentQueue<TVal>();

	private ConcurrentQueue<TVal> PreloadedItems = new ConcurrentQueue<TVal>();
	// Content worker reports items that did not fit. Only the render owner
	// removes expired, unqueued dictionary entries; they never reached LoadedItems.
	private ConcurrentQueue<TVal> ItemsRejectedByBudget = new();
	private HashSet<TVal> BudgetRejected = new(ReferenceEqualityComparer.Instance);

	private LinkedList<TVal> LoadedItems = new LinkedList<TVal>();

	public Dictionary<TKey, TVal> CacheItems = new Dictionary<TKey, TVal>();

	public int ExtraLoadedCount;

	public override int QueueLength
	{
		get
		{
			lock (LoadQueueLock)
				return ItemsToLoad.Count;
		}
	}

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
		lock (LoadQueueLock)
		{
			foreach (var (queued, _) in ItemsToLoad.UnorderedItems)
				items.Add(queued);
			ItemsToLoad.Clear();
		}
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
		while (TryDequeueLoad(out result))
		{
			if (result.IsLoaded || !result.LoadQueued)
			{
				continue; // Duplicate entry of an item already loaded or rejected.
			}
			if (LastFrameTime - Volatile.Read(ref result.LastUseTime) > CacheTime)
			{
				// Nobody asked for it recently (camera moved on): do not spend VRAM or upload time on it.
				result.LoadQueued = false;
				StaleLoadsSkipped++;
				ItemsRejectedByBudget.Enqueue(result);
				continue;
			}
			LoadedCount++;
			long useAfter = Interlocked.Read(in CacheUse) + result.DataSize;
			bool fits = useAfter <= CacheLimit;
			if (!fits && (result.LoadPriority < AlwaysLoadDistance || useAfter <= CacheLimit * HardLimitFactor))
			{
				fits = true;
				OverBudgetLoads++;
			}
			if (fits)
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
				RejectedByBudget++;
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

	private bool TryDequeueLoad(out TVal item)
	{
		lock (LoadQueueLock)
			return ItemsToLoad.TryDequeue(out item, out _);
	}

	private void EnqueueLoad(TVal item, float priority)
	{
		item.QueuedPriority = priority;
		lock (LoadQueueLock)
			ItemsToLoad.Enqueue(item, (priority, loadOrder++));
	}

	/// <summary>Updates the per-frame nearest distance and (re)queues the item for upload.</summary>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private void RequestLoad(TVal value, float priority)
	{
		if (value.PriorityTime != LastFrameTime)
		{
			value.PriorityTime = LastFrameTime;
			value.LoadPriority = priority;
		}
		else if (priority < value.LoadPriority)
		{
			value.LoadPriority = priority;
		}
		if (value.IsLoaded)
			return;
		if (!value.LoadQueued)
		{
			value.LoadQueued = true;
			EnqueueLoad(value, value.LoadPriority);
		}
		else if (value.LoadPriority < value.QueuedPriority * 0.5f - 1f)
		{
			EnqueueLoad(value, value.LoadPriority); // Became much nearer: move it up.
		}
	}

	public override void UnloadProc()
	{
		EvictOverBudget();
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

	/// <summary>Above <see cref="EvictHighWater"/> of the limit, unloads items not drawn this frame, least
	/// recently used and farthest first, until use is under <see cref="EvictLowWater"/>. This runs while a frame is being
	/// drawn, so what the previous frame showed goes only while use is above the limit itself.</summary>
	private void EvictOverBudget()
	{
		long use = Interlocked.Read(in CacheUse);
		if (CacheLimit <= 0 || use <= CacheLimit * EvictHighWater)
			return;
		long target = (long)(CacheLimit * EvictLowWater);
		var candidates = new List<LinkedListNode<TVal>>();
		for (var node = LoadedItems.First; node != null; node = node.Next)
		{
			if (Volatile.Read(ref node.Value.LastUseTime) < LastFrameTime)
				candidates.Add(node);
		}
		candidates.Sort((a, b) =>
		{
			int c = Volatile.Read(ref a.Value.LastUseTime).CompareTo(Volatile.Read(ref b.Value.LastUseTime));
			return c != 0 ? c : b.Value.LoadPriority.CompareTo(a.Value.LoadPriority);
		});
		foreach (var node in candidates)
		{
			if (use <= target)
				break;
			var item = node.Value;
			if (use <= CacheLimit && Volatile.Read(ref item.LastUseTime) >= PreviousFrameTime)
				break;
			LoadedItems.Remove(node);
			ItemsToUnload.Enqueue(item);
			use -= item.DataSize;
			EvictedBytes += item.DataSize;
			EvictedItems++;
		}
	}

	public override void RenderThreadSync(double currentTime)
	{
		if (currentTime != LastFrameTime)
			PreviousFrameTime = LastFrameTime;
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
	public TVal Get(TKey key) => Get(key, float.MaxValue / 4f);

	/// <param name="priority">Camera distance of the requester; nearer items upload first.</param>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public TVal Get(TKey key, float priority)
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
		RequestLoad(value, priority);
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
