using System.Collections.Concurrent;

namespace Vanta.Core.Engine;

public abstract class StreamingCache
{
	public long CurrentFrame;

	public long CacheFrameCount = 2L;

	public ConcurrentQueue<Asset> AssetQueue = new ConcurrentQueue<Asset>();

	public virtual void BeginFrame()
	{
		CurrentFrame++;
		Asset result;
		while (AssetQueue.TryDequeue(out result))
		{
			if (result.Piece == null)
			{
				result.LoadPiece();
			}
		}
	}

	public void RequestLoadAsset(Asset a)
	{
		if (a.Piece == null)
		{
			AssetQueue.Enqueue(a);
		}
	}

	public virtual void Invalidate(string gamepath)
	{
	}

	public virtual void SetPinned(string gamepath, bool pinned)
	{
	}
}
