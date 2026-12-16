using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class HierarchyUI : UIControl
{
	public Player Player;

	public EditorScene Editor;

	public UITabManager<HierarchyUIPage> TabManager;

	public HierarchyUIEntityPage EntityPage;

	public HierarchyUIPiecePage PiecePage;

	public HierarchyUILODPage LODPage;

	public EditorSelectionItem[] EditorSelectionItems;

	public ProjectItem[] ProjectSelectionItems;

	public HierarchyUI(Player player, PlayerUICreateOptions createOpt = PlayerUICreateOptions.All)
	{
		SetDesignSize(400f, 1040f);
		Anchor = UIAnchor.All;
		Player = player;
		Editor = player.GetEditor();
		EntityPage = new HierarchyUIEntityPage(this);
		PiecePage = new HierarchyUIPiecePage(this);
		LODPage = new HierarchyUILODPage(this);
		TabManager = new UITabManager<HierarchyUIPage>(this, tabStripVertical: false);
		TabManager.TabStripPos = new Vector2(10f, 0f);
		TabManager.CreateTabStrip();
		TabManager.AddPage(EntityPage, updateTabs: false);
		TabManager.AddPage(PiecePage, updateTabs: false);
		TabManager.AddPage(LODPage, updateTabs: false);
		TabManager.UpdateTabs();
		Player.OnEditorNotify += Player_OnEditorNotify;
	}

	public void SetTabsVisibility(bool entity, bool piece, bool lod)
	{
		TabManager.ClearPages();
		if (entity)
		{
			TabManager.AddPage(EntityPage, updateTabs: false);
		}
		if (piece)
		{
			TabManager.AddPage(PiecePage, updateTabs: false);
		}
		if (lod)
		{
			TabManager.AddPage(LODPage, updateTabs: false);
		}
		TabManager.UpdateTabs();
	}

	private void Player_OnEditorNotify(EditorNotifyType type, object arg)
	{
		switch (type)
		{
		case EditorNotifyType.LevelChanged:
			Editor_LevelChanged();
			break;
		case EditorNotifyType.SelectionChanged:
			Editor_SelectionChanged(arg as EditorSelection);
			break;
		case EditorNotifyType.ProjectSelectionUIChanged:
			Project_SelectionUIChanged(arg as ProjectItem[]);
			break;
		}
	}

	private void Editor_LevelChanged()
	{
		ProjectSelectionItems = null;
		EditorSelectionItems = null;
		EntityPage?.LoadTree(null, null);
		PiecePage?.LoadTree(null, null);
		LODPage?.LoadTree(null, null);
	}

	private void Editor_SelectionChanged(EditorSelection selection)
	{
		EditorSelectionItem[] array = selection?.Items;
		array = ((array != null && array.Length != 0) ? array : null);
		if (EditorSelectionItems != array)
		{
			EditorSelectionItems = array;
			EntityPage?.LoadTree(array, null);
			PiecePage?.LoadTree(array, null);
			LODPage?.LoadTree(array, null);
		}
	}

	private void Project_SelectionUIChanged(ProjectItem[] selection)
	{
		if (ProjectSelectionItems != selection)
		{
			ProjectSelectionItems = selection;
			if (selection != null)
			{
				EntityPage?.LoadTree(null, selection);
				PiecePage?.LoadTree(null, selection);
				LODPage?.LoadTree(null, selection);
			}
		}
	}
}
