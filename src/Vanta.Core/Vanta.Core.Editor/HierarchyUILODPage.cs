using System.Collections.Generic;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class HierarchyUILODPage : HierarchyUIPage
{
	public Entity CurrentLOD;

	public HierarchyUILODPage(HierarchyUI ui)
		: base(ui, "LOD", 300)
	{
		CreateTree();
		Tree.OnSelectedNodeChanged += Tree_OnSelectedNodeChanged;
		CreateRefreshButton().OnClick += RefreshButton_OnClick;
		NeedsUpdate = true;
	}

	public void LoadTree(EditorSelectionItem[] editorSel, ProjectItem[] projectSel)
	{
		Entity entity = null;
		if (editorSel != null && editorSel.Length != 0)
		{
			ref EditorSelectionItem reference = ref editorSel[^1];
			entity = reference.ActualEntity?.LodParent ?? reference.ActualEntity;
		}
		else if (projectSel != null && projectSel.Length != 0)
		{
			_ = projectSel[^1]?.EditorObject;
			return;
		}
		if (CurrentLOD != null)
		{
			for (Entity entity2 = CurrentLOD; entity2 != null; entity2 = entity2.LodParent)
			{
				if (entity2 == entity)
				{
					entity = CurrentLOD;
					break;
				}
			}
		}
		if (entity != CurrentLOD)
		{
			CurrentLOD = entity;
			Tree.ClearNodes();
			GroupNodes.Clear();
			ObjectNodes.Clear();
			SelectNodes.Clear();
			if (entity != null)
			{
				Entity entity3 = entity;
				while (entity3.LodParent != null)
				{
					entity3 = entity3.LodParent;
				}
				AddLodNode(entity3, null);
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
				if (selectedNode.Tag != null)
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

	private void AddLodNode(Entity lod, UITreeNode parentNode)
	{
		if (lod == null)
		{
			return;
		}
		UITreeNode uITreeNode = Tree.AddNode(parentNode, lod.Name);
		uITreeNode.Tag = lod;
		if (parentNode == null)
		{
			uITreeNode.SetExpanded(expanded: true);
		}
		ObjectNodes[lod] = uITreeNode;
		AddGoToButton(uITreeNode, lod).OnClick += GoToButton_OnClick;
		AddVisButton(uITreeNode, lod.Enabled).OnClick += VisButton_OnClick;
		HashSet<Entity> lodChildren = lod.LodChildren;
		if (lodChildren == null)
		{
			return;
		}
		foreach (Entity item in lodChildren)
		{
			AddLodNode(item, uITreeNode);
		}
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
		CurrentLOD = null;
		LoadTree(Hierarchy.EditorSelectionItems, null);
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
			if (selectedNode.Tag is Entity ent)
			{
				EditorSelectionItem item = new EditorSelectionItem(currentLevel, ent);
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
		if (hoveredNode != null && hoveredNode.Tag is Entity e)
		{
			Hierarchy.Editor?.RenderEntityOutline(e);
		}
	}
}
