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

	public Renderer Renderer;

	public abstract void Init(T i);

	public abstract void Load(Device d);

	public abstract void Unload();
}
