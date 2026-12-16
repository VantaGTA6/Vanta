using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class MaterialBrowser : UITileBrowser
{
	public EditorScene Editor;

	public Player Player;

	public Level Level;

	public List<Material> MaterialList = new List<Material>();

	public List<MaterialBrowserTile> MaterialTiles = new List<MaterialBrowserTile>();

	public UITabStrip TypeTabs;

	public string CurrentType = "Materials";

	public UIButton NewButton;

	public UIPopupMenu NewPopup;

	public Material SelectedMaterial => (ResultsBox.SelectedItem as MaterialBrowserTile)?.Material;

	public event UIControlEventHandler OnSelectedMaterialChanged;

	public MaterialBrowser(Player player, float w = 400f, float h = 450f)
		: base(w, h, 25f)
	{
		Editor = player.GetEditor();
		Player = player;
		NeedsUpdate = true;
		UIText uIText = new UIText("[ WORK IN PROGRESS ]", autosize: true);
		uIText.SetDesignPosition(10f, 5f);
		Add(uIText);
		SearchBox.Visible = false;
		ResultsLabel.Visible = false;
		TileSizeDropdown.Visible = false;
		ResultsBox.Visible = false;
		SelectedItemNameText.Visible = false;
		TypeTabs = new UITabStrip();
		TypeTabs.SetDesignSize(w, 35f);
		TypeTabs.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		TypeTabs.TabButtonOffset = new Vector2(10f, 0f);
		TypeTabs.TabButtonAutoSize = true;
		TypeTabs.TabButtonSpacing = 3f;
		TypeTabs.AddButton("Materials");
		TypeTabs.AddButton("Textures");
		TypeTabs.OnTabSelected += TypeTabs_OnTabSelected;
		NewButton = new UIButton("New...");
		NewButton.SetDesignSize(70f, 29f);
		NewButton.SetDesignPosition(w - NewButton.Size.X - 10f, 0f);
		NewButton.TextOffset = new Vector2(0f, 5f);
		NewButton.Anchor = UIAnchor.Right | UIAnchor.Top;
		NewButton.OnClick += NewButton_OnClick;
		Add(NewButton);
		NewPopup = new UIPopupMenu();
		NewPopup.AddItem("Texture Generator...", NewTextureGenerator);
		Add(NewPopup);
		ResultsBox.HiddenItemAction = ResultsBox_HiddenItemAction;
		ResultsBox.VisibleItemAction = ResultsBox_VisibleItemAction;
		OnSelectedTileChanged += MaterialBrowser_OnSelectedTileChanged;
	}

	private void TypeTabs_OnTabSelected(UIControl control)
	{
		SelectCurrentType((control as UIButton)?.Text);
	}

	private void NewButton_OnClick(UIControl control, int button)
	{
		NewPopup.PopupPosition = NewButton.GetCanvasPosition(default(Vector2)) + new Vector2(0f, NewButton.Size.Y);
		NewPopup.ShowPopup();
	}

	private void NewMaterial()
	{
	}

	private void NewTextureGenerator()
	{
		TextureGenWindow textureGenWindow = new TextureGenWindow();
		textureGenWindow.Maximise(animate: false);
		textureGenWindow.Show(Player.UI, focus: true);
	}

	private void ResultsBox_HiddenItemAction(UIItem item)
	{
		(item as MaterialBrowserTile)?.Clear();
	}

	private void ResultsBox_VisibleItemAction(UIItem item)
	{
		(item as MaterialBrowserTile)?.EnsurePiece();
	}

	private void MaterialBrowser_OnSelectedTileChanged(UIControl control)
	{
		if (OnSelectedMaterialChanged != null)
		{
			OnSelectedMaterialChanged(this);
		}
	}

	public override void Update()
	{
		Level level = Player?.Level;
		if (level != Level)
		{
			Level = level;
			ShowLoadingText();
			MaterialList.Clear();
			Level?.GetMaterials(0u, MaterialList);
			BuildTiles();
			Search();
		}
		base.Update();
	}

	protected override void BuildTiles()
	{
		base.BuildTiles();
		MaterialTiles.Clear();
		foreach (Material material in MaterialList)
		{
			if (material != null)
			{
				MaterialBrowserTile item = new MaterialBrowserTile(material, TileSize, TileSize);
				MaterialTiles.Add(item);
			}
		}
		MaterialTiles.Sort((MaterialBrowserTile a, MaterialBrowserTile b) => a.Name.CompareTo(b.Name));
		Tiles.AddRange(MaterialTiles);
	}

	private void SelectCurrentType(string type)
	{
		CurrentType = type;
		if (!(type == "Materials"))
		{
			_ = type == "Textures";
		}
	}
}
