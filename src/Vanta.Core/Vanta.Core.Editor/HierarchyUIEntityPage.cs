using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class HierarchyUIEntityPage : HierarchyUIPage
{
	public Level CurrentLevel;

	public BaseObject CurrentContainer;

	public HierarchyUIEntityPage(HierarchyUI ui)
		: base(ui, "Entity", 100)
	{
		CreateTree();
		Tree.OnSelectedNodeChanged += Tree_OnSelectedNodeChanged;
		CreateRefreshButton().OnClick += RefreshButton_OnClick;
		NeedsUpdate = true;
	}

	public void LoadTree(EditorSelectionItem[] editorSel, ProjectItem[] projectSel)
	{
		Level level = Hierarchy.Editor?.CurrentLevel;
		BaseObject baseObject = null;
		if (editorSel != null && editorSel.Length != 0)
		{
			ref EditorSelectionItem reference = ref editorSel[^1];
			level = reference.ActualEntity?.Level;
			if (level == null)
			{
				baseObject = reference.Object?.GetContainer();
				level = baseObject as Level;
			}
		}
		else if (projectSel != null && projectSel.Length != 0)
		{
			BaseObject baseObject2 = projectSel[^1]?.EditorObject;
			level = baseObject2 as Level;
			if (level == null)
			{
				baseObject = baseObject2;
			}
		}
		if (level != CurrentLevel || baseObject != CurrentContainer)
		{
			CurrentLevel = level;
			CurrentContainer = baseObject;
			Tree.ClearNodes();
			GroupNodes.Clear();
			ObjectNodes.Clear();
			SelectNodes.Clear();
			if (level != null)
			{
				UITreeNode uITreeNode = Tree.AddNode(null, level.Name);
				uITreeNode.Tag = level;
				uITreeNode.SetExpanded(expanded: true);
				GroupNodes.Clear();
				foreach (Entity entity in level.Entities)
				{
					EnsureEntityNode(entity, uITreeNode);
				}
				if (level.TempEntities != null)
				{
					foreach (Entity tempEntity in level.TempEntities)
					{
						EnsureEntityNode(tempEntity, uITreeNode);
					}
				}
				if (level.Helpers != null)
				{
					foreach (Entity helper in level.Helpers)
					{
						EnsureEntityNode(helper, uITreeNode);
					}
				}
			}
		}
		if (projectSel == null)
		{
			SyncSelection(editorSel, projectSel);
		}
	}

	public void SyncSelection(EditorSelectionItem[] editorSel, ProjectItem[] projectSel)
	{
		SelectNodes.Clear();
		if (editorSel != null)
		{
			for (int i = 0; i < editorSel.Length; i++)
			{
				EditorSelectionItem editorSelectionItem = editorSel[i];
				BaseObject key = editorSelectionItem.ActualEntity ?? editorSelectionItem.Object;
				ObjectNodes.TryGetValue(key, out var value);
				if (value != null)
				{
					SelectNodes.Add(value);
				}
			}
		}
		if (projectSel != null)
		{
			for (int i = 0; i < projectSel.Length; i++)
			{
				BaseObject editorObject = projectSel[i].EditorObject;
				ObjectNodes.TryGetValue(editorObject, out var value2);
				if (value2 != null)
				{
					SelectNodes.Add(value2);
				}
			}
		}
		if (SelectNodes.Count == 0)
		{
			bool flag = true;
			foreach (UITreeNode selectedNode in Tree.SelectedNodes)
			{
				if (selectedNode.Tag != null && selectedNode.Tag != CurrentLevel && selectedNode.Tag != CurrentContainer)
				{
					flag = false;
					break;
				}
			}
			if (flag)
			{
				SelectNodes.Clear();
				return;
			}
		}
		Tree.SelectNodes(SelectNodes, raiseevent: false);
		Tree.EnsureSelectionVisible();
		SelectNodes.Clear();
	}

	public void Refresh()
	{
		CurrentLevel = null;
		CurrentContainer = null;
		LoadTree(Hierarchy.EditorSelectionItems, null);
	}

	private UITreeNode EnsureGroupNode(string group, UITreeNode levelnode)
	{
		if (string.IsNullOrEmpty(group))
		{
			return null;
		}
		GroupNodes.TryGetValue(group, out var value);
		if (value == null)
		{
			value = Tree.AddNode(levelnode, group);
			value.Text.ForeColour.Alpha = 0.75f;
			value.ExpandOnClick = true;
			GroupNodes[group] = value;
		}
		return value;
	}

	private UITreeNode EnsureEntityNode(Entity ent, UITreeNode levelnode)
	{
		if (ent == null)
		{
			return null;
		}
		string text = ent.EditorGroup;
		if (string.IsNullOrEmpty(text) && (uint)ent.HelperType != 0)
		{
			text = ent.HelperType.ToString();
		}
		UITreeNode parentNode = EnsureGroupNode(text, levelnode) ?? levelnode;
		UITreeNode uITreeNode = Tree.AddNode(parentNode, ent.Name);
		uITreeNode.Tag = ent;
		ObjectNodes[ent] = uITreeNode;
		AddGoToButton(uITreeNode, ent).OnClick += GoToButton_OnClick;
		AddVisButton(uITreeNode, ent.Enabled).OnClick += VisButton_OnClick;
		return uITreeNode;
	}

	private void VisButton_OnClick(UIControl control, int button)
	{
		ToggleObjectVis(control);
	}

	private void GoToButton_OnClick(UIControl control, int button)
	{
		GoToEntity(control?.Tag as Entity);
	}

	private void RefreshButton_OnClick(UIControl control, int button)
	{
		Refresh();
	}

	private void Tree_OnSelectedNodeChanged(UIControl control)
	{
		EditorScene editor = Hierarchy.Editor;
		if (editor == null)
		{
			return;
		}
		Level currentLevel = editor.CurrentLevel;
		if (currentLevel == null)
		{
			return;
		}
		List<EditorSelectionItem> list = new List<EditorSelectionItem>();
		foreach (UITreeNode selectedNode in Tree.SelectedNodes)
		{
			if (selectedNode.Tag is Entity entity && entity != CurrentLevel)
			{
				EditorSelectionItem item = new EditorSelectionItem(currentLevel, entity);
				list.Add(item);
			}
		}
		if (list.Count > 0)
		{
			editor.Select(list);
			ShowSidebarIfNotVisible();
		}
	}

	public override void Update()
	{
		base.Update();
		UITreeNode hoveredNode = Tree.HoveredNode;
		if (hoveredNode != null && hoveredNode.Tag is Entity entity && entity != CurrentLevel)
		{
			Hierarchy.Editor?.RenderEntityOutline(entity);
		}
	}
}
