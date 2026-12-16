namespace Vanta.Core.Shaders;

public abstract class ShaderResourceCacheItem
{
	public long LastUseFrame;

	public abstract void Dispose();
}
