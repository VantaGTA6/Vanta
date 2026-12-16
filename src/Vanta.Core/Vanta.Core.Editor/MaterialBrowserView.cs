using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class MaterialBrowserView : UIViewTileSceneView
{
	public MaterialBrowserTile Tile;

	public MaterialBrowserView(MaterialBrowserTile tile, int w, int h)
		: base(null, w, h, 2f)
	{
		Tile = tile;
	}

	public override void CreateEntity(bool initialLoad)
	{
		Entity = Tile?.MaterialInst;
	}

	public override void CreateScene()
	{
		TileScene = new UIViewTileScene("MaterialBrowser");
		Scene = TileScene;
	}
}
