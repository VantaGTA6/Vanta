using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class ObjectBrowser : UITileBrowser
{
	public EditorScene Editor;

	public Player Player;

	public Level Level;

	public Game Game;

	public AssetBrowserTile[] AssetTiles;

	public PrefabManager PrefabManager;

	public string[] PrefabTypes;

	public PrefabBrowserTile[] PrefabTiles;

	public UITabStrip TypeTabs;

	public string CurrentType = "Assets";

	public Asset SelectedAsset => (SelectedTile as AssetBrowserTile)?.Asset;

	/// <summary>Models shown at a time when the level searches its own catalogue.</summary>
	private const int CatalogueLimit = 150;

	private bool Catalogue;

	private int CatalogueTotal;

	private int AssetSearch;

	public Prefab SelectedPrefab => (SelectedTile as PrefabBrowserTile)?.Prefab;

	public event UIControlEventHandler OnObjectSelected;

	public ObjectBrowser(Player player, float w = 400f, float h = 450f)
		: base(w, h, 25f)
	{
		Editor = player.GetEditor();
		Player = player;
		NeedsUpdate = true;
		TypeTabs = new UITabStrip();
		TypeTabs.SetDesignSize(w, 35f);
		TypeTabs.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		TypeTabs.TabButtonOffset = new Vector2(10f, 0f);
		TypeTabs.TabButtonAutoSize = true;
		TypeTabs.TabButtonSpacing = 3f;
		TypeTabs.AddButton("Assets");
		TypeTabs.OnTabSelected += TypeTabs_OnTabSelected;
		Add(TypeTabs);
		ResultsBox.HiddenItemAction = ResultsBox_HiddenItemAction;
		ResultsBox.VisibleItemAction = ResultsBox_VisibleItemAction;
		OnSelectedTileChanged += ObjectBrowser_OnSelectedTileChanged;
	}

	public override void Update()
	{
		Game game = Player?.GetGame();
		Level level = Player?.Level;
		if (level != Level)
		{
			Level = level;
			UpdateAssets();
		}
		if (game != Game)
		{
			Game = game;
			UpdatePrefabTypes();
		}
		base.Update();
	}

	private void UpdateAssets()
	{
		Level level = Level;
		if (level == null)
		{
			return;
		}
		ShowLoadingText();
		int search = ++AssetSearch;
		string term = SearchBox.Text;
		Task.Run(() =>
		{
			List<Asset> list = level.FindAssets(term, CatalogueLimit, out int total);
			bool catalogue = list != null;
			list ??= new List<Asset>();
			List<AssetBrowserTile> list2 = new List<AssetBrowserTile>();
			if (!catalogue)
				level.GetAssets(0u, list);
			foreach (Asset item2 in list)
			{
				if (!string.IsNullOrEmpty(item2?.Name))
				{
					AssetBrowserTile item = new AssetBrowserTile(item2, TileSize, TileSize);
					list2.Add(item);
				}
			}
			if (!catalogue)
				list2.Sort((AssetBrowserTile a, AssetBrowserTile b) => a.Name.CompareTo(b.Name));
			Invoke(() =>
			{
				// a later search is on its way
				if (search != AssetSearch)
					return;
				Catalogue = catalogue;
				CatalogueTotal = total;
				AssetTiles = list2.ToArray();
				if (CurrentType == "Assets")
					RefreshTiles();
			});
		});
	}

	protected override void SearchTextChanged()
	{
		if (Catalogue && CurrentType == "Assets")
			UpdateAssets();
		else
			base.SearchTextChanged();
	}

	protected override bool SearchMatch(UIItem tile, string term) =>
		(Catalogue && CurrentType == "Assets") || base.SearchMatch(tile, term);

	protected override int ResultCount => Catalogue && CurrentType == "Assets" ? CatalogueTotal : base.ResultCount;

	private void UpdatePrefabTypes()
	{
		Game game = Game;
		if (game != null)
		{
			Task.Run(() =>
			{
				PrefabManager = game?.GetPrefabManager();
				PrefabTypes = PrefabManager?.GetTypeList();
				Invoke(UpdateTabs);
			});
		}
	}

	private void UpdatePrefabs(string type)
	{
		ShowLoadingText();
		Task.Run(() =>
		{
			string[] array = PrefabManager?.GetPrefabList(type);
			List<PrefabBrowserTile> list = new List<PrefabBrowserTile>();
			if (array != null)
			{
				string[] array2 = array;
				foreach (string text in array2)
				{
					if (!string.IsNullOrEmpty(text))
					{
						PrefabBrowserTile item = new PrefabBrowserTile(Editor, PrefabManager, type, text, TileSize, TileSize);
						list.Add(item);
					}
				}
			}
			list.Sort((PrefabBrowserTile a, PrefabBrowserTile b) => a.Name.CompareTo(b.Name));
			PrefabTiles = list.ToArray();
			Invoke(() =>
			{
				CurrentType = type;
				RefreshTiles();
			});
		});
	}

	private void UpdateTabs()
	{
		TypeTabs.ClearButtons();
		TypeTabs.AddButton("Assets");
		if (PrefabTypes != null && PrefabTypes.Length != 0)
		{
			string[] prefabTypes = PrefabTypes;
			foreach (string text in prefabTypes)
			{
				TypeTabs.AddButton(text, autoSelectFirst: false);
			}
		}
	}

	private void TypeTabs_OnTabSelected(UIControl control)
	{
		SelectCurrentType((control as UIButton)?.Text);
	}

	private void ResultsBox_HiddenItemAction(UIItem item)
	{
		(item as AssetBrowserTile)?.Clear();
		(item as PrefabBrowserTile)?.Clear();
	}

	private void ResultsBox_VisibleItemAction(UIItem item)
	{
		(item as AssetBrowserTile)?.EnsurePiece();
		(item as PrefabBrowserTile)?.EnsurePiece();
	}

	private void ObjectBrowser_OnSelectedTileChanged(UIControl control)
	{
		if (OnObjectSelected != null)
		{
			OnObjectSelected(this);
		}
	}

	protected override void BuildTiles()
	{
		base.BuildTiles();
		if (CurrentType == "Assets")
		{
			if (AssetTiles != null)
			{
				Tiles.AddRange(AssetTiles);
			}
		}
		else if (PrefabTiles != null)
		{
			Tiles.AddRange(PrefabTiles);
		}
	}

	protected override void TileSizeChanged()
	{
		if (AssetTiles != null)
		{
			for (int i = 0; i < AssetTiles.Length; i++)
			{
				AssetBrowserTile assetBrowserTile = AssetTiles[i];
				if (assetBrowserTile != null)
				{
					AssetTiles[i] = new AssetBrowserTile(assetBrowserTile.Asset, TileSize, TileSize);
				}
			}
		}
		if (PrefabTiles != null)
		{
			for (int j = 0; j < PrefabTiles.Length; j++)
			{
				PrefabBrowserTile prefabBrowserTile = PrefabTiles[j];
				if (prefabBrowserTile != null)
				{
					PrefabTiles[j] = new PrefabBrowserTile(Editor, PrefabManager, prefabBrowserTile.PrefabType, prefabBrowserTile.Name, TileSize, TileSize);
				}
			}
		}
		RefreshTiles();
	}

	private void SelectCurrentType(string type)
	{
		if (type == "Assets")
		{
			CurrentType = type;
			RefreshTiles();
		}
		else
		{
			UpdatePrefabs(type);
		}
	}

	private void Invoke(Action a)
	{
		Editor.EditorUI.Canvas.Invoke(a);
	}
}
