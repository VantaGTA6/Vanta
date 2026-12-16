namespace Vanta.Core.Engine;

public struct StreamingCacheEntry
{
	public long LastUseFrame;

	public object Object;

	public bool Pinned;
}
