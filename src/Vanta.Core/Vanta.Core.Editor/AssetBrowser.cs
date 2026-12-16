using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class AssetBrowser : UITileBrowser
{
	public Level Level;

	public bool LevelChangedFlag;

	public List<Asset> AssetList = new List<Asset>();

	public List<AssetBrowserTile> AssetTiles = new List<AssetBrowserTile>();

	public Asset SelectedAsset => (ResultsBox.SelectedItem as AssetBrowserTile)?.Asset;

	public event UIControlEventHandler OnSelectedAssetChanged;

	public AssetBrowser(float w = 400f, float h = 450f)
		: base(w, h)
	{
		NeedsUpdate = true;
		ResultsBox.HiddenItemAction = ResultsBox_HiddenItemAction;
		ResultsBox.VisibleItemAction = ResultsBox_VisibleItemAction;
		OnSelectedTileChanged += AssetBrowser_OnSelectedTileChanged;
	}

	public void SetLevel(Level level)
	{
		bool levelChangedFlag = Level != level;
		Level = level;
		LevelChangedFlag = levelChangedFlag;
	}

	private void ResultsBox_HiddenItemAction(UIItem item)
	{
		(item as AssetBrowserTile)?.Clear();
	}

	private void ResultsBox_VisibleItemAction(UIItem item)
	{
		(item as AssetBrowserTile)?.EnsurePiece();
	}

	private void AssetBrowser_OnSelectedTileChanged(UIControl control)
	{
		if (OnSelectedAssetChanged != null)
		{
			OnSelectedAssetChanged(this);
		}
	}

	public override void Update()
	{
		if (LevelChangedFlag)
		{
			AssetList.Clear();
			Level?.GetAssets(0u, AssetList);
			BuildTiles();
			Search();
			LevelChangedFlag = false;
		}
		base.Update();
	}

	protected override void BuildTiles()
	{
		base.BuildTiles();
		AssetTiles.Clear();
		foreach (Asset asset in AssetList)
		{
			if (asset != null)
			{
				AssetBrowserTile item = new AssetBrowserTile(asset, TileSize, TileSize);
				AssetTiles.Add(item);
			}
		}
		AssetTiles.Sort((AssetBrowserTile a, AssetBrowserTile b) => a.Name.CompareTo(b.Name));
		Tiles.AddRange(AssetTiles);
	}
}
