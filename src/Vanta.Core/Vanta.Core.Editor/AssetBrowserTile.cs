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
		if (Label != null && a.Name.Length > MaxLabel(w))
		{
			// Long names differ at the end: prop_am_bench_22a, prop_am_bench_22b.
			Label.TextAutoEllipsis = false;
			Label.SetText("…" + a.Name[^(MaxLabel(w) - 1)..]);
			Label.ToolTipText = a.Name;
		}
	}

	private static int MaxLabel(int width) => System.Math.Max(4, (int)(width / 6.6f));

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
