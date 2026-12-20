using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public abstract class Renderable<T>
{
	public T Item;

	public volatile bool IsLoaded;

	public volatile bool LoadQueued;

	public double LastUseTime;

	public long LastStreamFrame;

	public bool RefreshReferences;

	public long DataSize;

	/// <summary>Upload priority: nearest camera distance requested in the current frame (lower loads first).</summary>
	public float LoadPriority = float.MaxValue;

	/// <summary>Frame time at which <see cref="LoadPriority"/> was last reset.</summary>
	public double PriorityTime = double.NaN;

	/// <summary>Priority the item was queued with (re-queued when it becomes much nearer).</summary>
	public float QueuedPriority = float.MaxValue;

	public Renderer Renderer;

	public abstract void Init(T i);

	public abstract void Load(Device d);

	public abstract void Unload();
}
