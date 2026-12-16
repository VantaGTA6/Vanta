using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class PrefabBrowserUI : UITileBrowser
{
	public EditorScene Editor;

	public Game Game;

	public bool GameChangedFlag;

	public PrefabManager PrefabManager;

	public UITabStrip TypeTabs;

	public string PrefabType;

	public List<string> PrefabNames = new List<string>();

	public List<PrefabBrowserTile> PrefabTiles = new List<PrefabBrowserTile>();

	public Prefab SelectedPrefab => (SelectedTile as PrefabBrowserTile)?.Prefab;

	public event UIControlEventHandler OnSelectedPrefabChanged;

	public PrefabBrowserUI(EditorScene editor, float w = 400f, float h = 450f)
		: base(w, h, 25f)
	{
		Editor = editor;
		NeedsUpdate = true;
		TypeTabs = new UITabStrip();
		TypeTabs.SetDesignSize(w, 35f);
		TypeTabs.TabButtonOffset = new Vector2(10f, 0f);
		TypeTabs.AddButton("(No Prefabs)");
		TypeTabs.OnTabSelected += TypeTabs_OnTabSelected;
		Add(TypeTabs);
		ResultsBox.HiddenItemAction = ResultsBox_HiddenItemAction;
		ResultsBox.VisibleItemAction = ResultsBox_VisibleItemAction;
		OnSelectedTileChanged += PrefabBrowserUI_OnSelectedTileChanged;
		ShowBrowseUI(show: false);
	}

	public void SetGame(Game game)
	{
		bool gameChangedFlag = Game != game;
		Game = game;
		GameChangedFlag = gameChangedFlag;
	}

	private void ResultsBox_HiddenItemAction(UIItem item)
	{
		(item as PrefabBrowserTile)?.Clear();
	}

	private void ResultsBox_VisibleItemAction(UIItem item)
	{
		(item as PrefabBrowserTile)?.EnsurePiece();
	}

	private void PrefabBrowserUI_OnSelectedTileChanged(UIControl control)
	{
		if (OnSelectedPrefabChanged != null)
		{
			OnSelectedPrefabChanged(this);
		}
	}

	private void TypeTabs_OnTabSelected(UIControl control)
	{
		SelectPrefabType((control as UIButton)?.Text);
	}

	public override void Update()
	{
		if (GameChangedFlag)
		{
			InitPrefabTypes();
			GameChangedFlag = false;
		}
		base.Update();
	}

	private void InitPrefabTypes()
	{
		Task.Run(() =>
		{
			PrefabManager pfm = Game?.GetPrefabManager();
			string[] ptl = pfm?.GetTypeList();
			Invoke(() =>
			{
				PrefabManager = pfm;
				PrefabType = null;
				TypeTabs.ClearButtons();
				if (ptl != null && ptl.Length != 0)
				{
					string[] array = ptl;
					foreach (string text in array)
					{
						TypeTabs.AddButton(text, autoSelectFirst: false);
					}
				}
				else
				{
					TypeTabs.AddButton("(No Prefabs)");
				}
				SelectPrefabType(null);
			});
		});
	}

	private void SelectPrefabType(string type)
	{
		Task.Run(() =>
		{
			string[] pnl = PrefabManager?.GetPrefabList(type);
			Invoke(() =>
			{
				PrefabType = type;
				PrefabNames.Clear();
				if (pnl != null && pnl.Length != 0)
				{
					PrefabNames.AddRange(pnl);
				}
				BuildTiles();
				Search();
				ShowBrowseUI(!string.IsNullOrEmpty(type));
			});
		});
	}

	protected override void BuildTiles()
	{
		base.BuildTiles();
		PrefabTiles.Clear();
		foreach (string prefabName in PrefabNames)
		{
			if (!string.IsNullOrEmpty(prefabName))
			{
				PrefabBrowserTile item = new PrefabBrowserTile(Editor, PrefabManager, PrefabType, prefabName, TileSize, TileSize);
				PrefabTiles.Add(item);
			}
		}
		PrefabTiles.Sort((PrefabBrowserTile a, PrefabBrowserTile b) => a.Name.CompareTo(b.Name));
		Tiles.AddRange(PrefabTiles);
	}

	private void ShowBrowseUI(bool show)
	{
		SearchBox.Visible = show;
		TileSizeDropdown.Visible = show;
		ResultsBox.Visible = show;
		ResultsLabel.Visible = show;
		SelectedItemNameText.Visible = show;
	}

	private void Invoke(Action a)
	{
		Editor.EditorUI.Canvas.Invoke(a);
	}
}
