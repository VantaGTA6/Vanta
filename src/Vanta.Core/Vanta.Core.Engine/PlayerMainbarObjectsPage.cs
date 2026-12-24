using Vanta.Core.Editor;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerMainbarObjectsPage : PlayerMainbarPage
{
	public ObjectBrowser ObjectBrowser;

	public PlayerMainbarObjectsPage(PlayerUI ui)
		: base(ui, "Objects", 200)
	{
		ObjectBrowser = new ObjectBrowser(Player, 400f, 1020f);
		ObjectBrowser.Anchor = UIAnchor.All;
		ObjectBrowser.SetTileSize(90);
		ObjectBrowser.ResultsBox.DrawBacking = false;
		ObjectBrowser.OnObjectSelected += ObjectBrowser_OnObjectSelected;
		ObjectBrowser.OnDragBegin += ObjectBrowser_OnDragBegin;
		ObjectBrowser.OnDragContinue += ObjectBrowser_OnDragContinue;
		ObjectBrowser.OnDragEnd += ObjectBrowser_OnDragEnd;
		Add(ObjectBrowser);
		ui.KeepCachedControls.Add(ObjectBrowser.ResultsBox);
	}

	private void ObjectBrowser_OnObjectSelected(UIControl control)
	{
		Prefab selectedPrefab = ObjectBrowser.SelectedPrefab;
		Asset selectedAsset = ObjectBrowser.SelectedAsset;
		if (selectedAsset != null)
		{
			Player.BeginPlaceAsset(selectedAsset);
			PlayerUI?.EditorUI?.Editor?.CreateTool?.UI?.SetAsset(selectedAsset);
		}
		else if (selectedPrefab != null)
		{
			Player.BeginPlacePrefab(selectedPrefab);
		}
	}

	private void ObjectBrowser_OnDragBegin(UIControl control)
	{
		Asset selectedAsset = ObjectBrowser.SelectedAsset;
		if (selectedAsset != null)
		{
			PlayerAsset item = new PlayerAsset(selectedAsset.Name, selectedAsset);
			PlayerUI.DragItemBegin(item);
		}
		else if (ObjectBrowser.SelectedTile is PrefabBrowserTile { PrefabInst: { } prefabInst, Prefab: { } prefab })
		{
			PlayerPrefab item2 = new PlayerPrefab(prefab.Name, prefab, prefabInst);
			PlayerUI.DragItemBegin(item2);
		}
	}

	private void ObjectBrowser_OnDragContinue(UIControl control)
	{
		PlayerUI.DragItemContinue(ObjectBrowser.ResultsBox);
	}

	private void ObjectBrowser_OnDragEnd(UIControl control)
	{
		PlayerUI.DragItemEnd();
	}
}
