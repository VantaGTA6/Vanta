using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class AssetBrowserTile : UIViewTile
{
	public Asset Asset;

	public AssetBrowserTile(Asset a, int w, int h)
		: base(null, w, h, a.Name)
	{
		Asset = a;
		View = new AssetBrowserView(a, w, h);
		EnsureTexture();
	}

	public override void Clear()
	{
		base.Clear();
		if (Asset.DelayLoad)
		{
			Asset.UnloadPiece();
		}
	}

	public override void EnsureTexture()
	{
		if (Asset != null && Asset.Piece != null)
		{
			base.EnsureTexture();
		}
	}

	public override void EnsurePiece()
	{
		if (Asset != null)
		{
			if (Asset.Piece != null)
			{
				Asset.Piece.ImmediateLoad = true;
				EnsureEntity();
				EnsureTexture();
			}
			else if (!Asset.LoadRequested && Asset.DelayLoad)
			{
				Asset.DelayLoadPiece();
			}
		}
	}
}
