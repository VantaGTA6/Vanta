using System.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class PrefabBrowserView : UIViewTileSceneView
{
	public PrefabBrowserTile Tile;

	public PrefabBrowserView(PrefabBrowserTile tile, int w, int h)
		: base(null, w, h, 2f)
	{
		Tile = tile;
		SetViewRotation(new Vector3(2.3f, 0.35f, 0f), update: false);
		SetLightDirection(new Vector3(0.2f, -0.1f, -0.2f));
	}

	public override void CreateEntity(bool initialLoad)
	{
		Entity = Tile?.PrefabInst;
	}

	public override void CreateScene()
	{
		TileScene = new UIViewTileScene("PrefabBrowser");
		Scene = TileScene;
	}
}
