using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class AssetBrowserView : UIViewTileSceneView
{
	public Asset Asset;

	public AssetBrowserView(Asset a, int w, int h)
		: base(null, w, h)
	{
		Asset = a;
	}

	public override void CreateEntity(bool initialLoad)
	{
		if (Asset != null && (!initialLoad || !Asset.DelayLoad))
		{
			Entity = Asset.CreateEntity();
		}
	}

	public override void CreateScene()
	{
		TileScene = new UIViewTileScene("AssetBrowser");
		Scene = TileScene;
	}
}
