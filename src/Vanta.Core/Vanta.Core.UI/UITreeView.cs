using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITreeView : UIScrollbox
{
	public float NodeHeight = 20f;

	public float NodeWidth;

	public float NodeSpacing;

	public float NodeIconSize = 18f;

	public float NodeIconSpacing = 1f;

	public float NodeIconTotalWidth = 20f;

	public float NodeArrowTotalWidth = 20f;

	public float NodeTextXOffset = 2f;

	public float NodeTextYOffset;

	public float ExpandAnimSpeed = 8f;

	public float ExpandAnimElapsed;

	public Vector2 TreePadding = new Vector2(0f, 0f);

	public bool SelectNextWrapping;

	public bool EnableMultipleSelection = true;

	public UITreeNode HoveredNode;

	public UITreeNode SelectedNode;

	public List<UITreeNode> SelectedNodes = new List<UITreeNode>();

	public UIHoverAnimColour HoverAnimColour;

	public UIFocusAnimColour FocusAnimColour;

	public static ColourF SelectionColour = new ColourF(UITextEdit.SelectionColourSetting.GetVector4());

	public static ColourF HoverColour = new ColourF(0.5f);

	public event UIControlEventHandler OnNodeSelected;

	public event UIControlEventHandler OnSelectedNodeChanged;

	public UITreeView(bool animate = true)
	{
		ContentAutoResize = false;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.5f);
		SetScrollIncrements(60f);
		if (animate)
		{
			HoverAnimColour = new UIHoverAnimColour(this);
			HoverAnimColour.OffColour = new ColourF(0f, 0f, 0f, 0.2f);
			HoverAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.35f);
			FocusAnimColour = new UIFocusAnimColour(this);
			FocusAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.15f);
			FocusAnimColour.Additive = true;
			SetAnims(HoverAnimColour, FocusAnimColour);
		}
	}

	public UITreeNode AddNode(UITreeNode parentNode, object obj)
	{
		UITreeNode uITreeNode = obj as UITreeNode;
		if (uITreeNode == null)
		{
			uITreeNode = new UITreeNode(this, parentNode, obj);
		}
		if (parentNode != null)
		{
			parentNode.AddChildNode(uITreeNode);
		}
		else
		{
			AddContent(uITreeNode);
		}
		return uITreeNode;
	}

	public void AddNodes(UITreeNode parentNode, IEnumerable<object> objs)
	{
		if (objs == null)
		{
			return;
		}
		foreach (object obj in objs)
		{
			AddNode(parentNode, obj);
		}
	}

	public void RemoveNode(UITreeNode node)
	{
		if (node.ParentNode != null)
		{
			node.ParentNode.RemoveChildNode(node);
		}
		else
		{
			RemoveContent(node);
		}
	}

	public void ClearNodes(bool updateScrollBars = true)
	{
		SelectedNode = null;
		SelectedNodes.Clear();
		ClearContent();
		if (updateScrollBars)
		{
			ContentArea.SetDesignSize(Vector3.Zero);
			UpdateScrollBars();
		}
	}

	public override void AnchorChildren()
	{
		NodeWidth = Size.X - TreePadding.X * 2f;
		UpdateScrollBars();
		UpdateContentPosition();
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (!Visible)
		{
			return;
		}
		List<UIControl> children = ContentArea.Children;
		if (children == null)
		{
			return;
		}
		int count = children.Count;
		if (count == 0)
		{
			return;
		}
		ExpandAnimElapsed = Canvas.ElapsedTime * ExpandAnimSpeed;
		Vector3 vector = -ContentArea.Position;
		Vector3 vector2 = vector + Size;
		Vector2 clientMousePosition = ContentArea.GetClientMousePosition();
		Vector3 nodePos = new Vector3(TreePadding, 0f);
		UITreeNode hovered = null;
		for (int i = 0; i < count; i++)
		{
			if (children[i] is UITreeNode uITreeNode)
			{
				uITreeNode.RecurseThreadSync(vector.Y, vector2.Y, clientMousePosition.Y, ref nodePos, ref hovered);
			}
		}
		UITreeNode node = (Hovered ? hovered : null);
		HoverNode(node);
		Vector3 designSize = ContentArea.DesignSize;
		Vector3 vector3 = new Vector3(Size.X, nodePos.Y + TreePadding.Y, designSize.Z);
		if (vector3 != designSize)
		{
			ContentArea.SetDesignSize(vector3);
			UpdateScrollBars();
		}
	}

	public override void MouseDown(int button, int clicks)
	{
		base.MouseDown(button, clicks);
		if (button != 0)
		{
			return;
		}
		UITreeNode hoveredNode = HoveredNode;
		bool add = (Canvas.KeyModifiers & InputKeys.Control) != 0;
		bool addrange = (Canvas.KeyModifiers & InputKeys.Shift) != 0;
		if (hoveredNode == null)
		{
			SelectNode(null, raiseevent: true, add, addrange);
			return;
		}
		bool flag = hoveredNode.HasChildNodes && hoveredNode.GetClientMousePosition().X < hoveredNode.ArrowIndent;
		if (hoveredNode.CanSelect && !flag)
		{
			SelectNode(hoveredNode, raiseevent: true, add, addrange);
		}
		if (hoveredNode.HasChildNodes && (flag || hoveredNode.ExpandOnClick))
		{
			hoveredNode.Expanded = !hoveredNode.Expanded;
		}
	}

	public void HoverNode(UITreeNode node)
	{
		if (HoveredNode != node)
		{
			if (HoveredNode != null)
			{
				HoveredNode.SetNodeHovered(hovered: false);
			}
			node?.SetNodeHovered(hovered: true);
			HoveredNode = node;
		}
	}

	public void SelectNodeByValue(object val, bool raiseevent = true, bool add = false)
	{
		UITreeNode node = FindNode(val);
		SelectNode(node, raiseevent, add);
	}

	public void SelectNode(UITreeNode node, bool raiseevent = true, bool add = false, bool addrange = false)
	{
		bool flag = false;
		if (node == null)
		{
			if ((add | addrange) && EnableMultipleSelection)
			{
				return;
			}
			foreach (UITreeNode selectedNode in SelectedNodes)
			{
				selectedNode?.SetSelected(selected: false);
			}
			SelectedNodes.Clear();
			if (SelectedNode != null)
			{
				SelectedNode.SetSelected(selected: false);
				SelectedNode = null;
				flag = true;
			}
		}
		else if (addrange && EnableMultipleSelection)
		{
			UITreeNode uITreeNode = SelectedNode;
			if (uITreeNode == null && SelectedNodes.Count > 0)
			{
				uITreeNode = SelectedNodes[SelectedNodes.Count - 1];
			}
			if (uITreeNode == null)
			{
				SelectedNodes.Clear();
				SelectedNodes.Add(node);
				SelectedNode = node;
				node.SetSelected(selected: true);
				flag = true;
			}
			else if (uITreeNode == node)
			{
				SelectedNodes.Remove(node);
				SelectedNode = ((SelectedNodes.Count > 0) ? SelectedNodes[SelectedNodes.Count - 1] : null);
				node.SetSelected(selected: false);
				flag = true;
			}
			else
			{
				bool flag2 = !node.Selected;
				List<UITreeNode> list = new List<UITreeNode>();
				GetAllNodes(list);
				Vector2 treePosition = uITreeNode.GetTreePosition();
				if (node.GetTreePosition().Y < treePosition.Y)
				{
					list.Reverse();
				}
				bool flag3 = false;
				foreach (UITreeNode item in list)
				{
					if (item == null)
					{
						continue;
					}
					bool flag4 = false;
					if (item == uITreeNode || item == node)
					{
						if (flag3)
						{
							flag4 = true;
						}
						flag3 = true;
					}
					if (flag3)
					{
						if (flag2)
						{
							if (!item.Selected)
							{
								SelectedNodes.Add(item);
								SelectedNode = item;
								item.SetSelected(selected: true);
							}
						}
						else if (item.Selected)
						{
							SelectedNodes.Remove(item);
							if (SelectedNode == item)
							{
								SelectedNode = ((SelectedNodes.Count > 0) ? SelectedNodes[SelectedNodes.Count - 1] : null);
							}
							item.SetSelected(selected: false);
						}
					}
					if (flag4)
					{
						break;
					}
				}
				flag = true;
			}
		}
		else if (add && EnableMultipleSelection)
		{
			bool flag5 = false;
			foreach (UITreeNode selectedNode2 in SelectedNodes)
			{
				if (selectedNode2 == node)
				{
					flag5 = true;
					break;
				}
			}
			if (flag5)
			{
				SelectedNodes.Remove(node);
				SelectedNode = ((SelectedNodes.Count > 0) ? SelectedNodes[SelectedNodes.Count - 1] : null);
				node.SetSelected(selected: false);
			}
			else
			{
				SelectedNodes.Add(node);
				SelectedNode = node;
				node.SetSelected(selected: true);
			}
			flag = true;
		}
		else
		{
			foreach (UITreeNode selectedNode3 in SelectedNodes)
			{
				if (selectedNode3 != node)
				{
					selectedNode3.SetSelected(selected: false);
					flag = true;
				}
			}
			SelectedNodes.Clear();
			SelectedNodes.Add(node);
			if (SelectedNode != node)
			{
				SelectedNode?.SetSelected(selected: false);
				node.SetSelected(selected: true);
				SelectedNode = node;
				flag = true;
			}
		}
		if (raiseevent)
		{
			if (OnNodeSelected != null)
			{
				OnNodeSelected(this);
			}
			if (flag && OnSelectedNodeChanged != null)
			{
				OnSelectedNodeChanged(this);
			}
		}
	}

	public void SelectNodes(IEnumerable<UITreeNode> nodes, bool raiseevent = true)
	{
		foreach (UITreeNode selectedNode in SelectedNodes)
		{
			selectedNode?.SetSelected(selected: false);
		}
		SelectedNodes.Clear();
		SelectedNode?.SetSelected(selected: false);
		SelectedNode = null;
		if (nodes != null)
		{
			foreach (UITreeNode node in nodes)
			{
				node?.SetSelected(selected: true);
				SelectedNode = node;
				SelectedNodes.Add(node);
				if (!EnableMultipleSelection)
				{
					break;
				}
			}
		}
		if (raiseevent)
		{
			if (OnNodeSelected != null)
			{
				OnNodeSelected(this);
			}
			if (OnSelectedNodeChanged != null)
			{
				OnSelectedNodeChanged(this);
			}
		}
	}

	public void GetAllNodes(List<UITreeNode> result, UITreeNode parent = null)
	{
		if (parent == null)
		{
			if (ContentArea.Children == null)
			{
				return;
			}
			{
				foreach (UIControl child in ContentArea.Children)
				{
					if (child is UITreeNode parent2)
					{
						GetAllNodes(result, parent2);
					}
				}
				return;
			}
		}
		result.Add(parent);
		if (parent.ChildNodes == null)
		{
			return;
		}
		foreach (UITreeNode childNode in parent.ChildNodes)
		{
			if (childNode != null)
			{
				GetAllNodes(result, childNode);
			}
		}
	}

	public UITreeNode FindNode(object val)
	{
		return null;
	}

	public UITreeNode FindNode(string text, int startIndex = 0)
	{
		return null;
	}

	public int GetSelectedIndex()
	{
		return -1;
	}

	public void SelectNextNode(int dir, bool add = false, bool addrange = false)
	{
	}

	public void SetNodeExpanded(UITreeNode node, bool expanded, bool animate = true)
	{
		if (node != null && node.HasChildNodes)
		{
			if (animate)
			{
				node.Expanded = expanded;
			}
			else
			{
				node.SetExpanded(expanded);
			}
		}
	}

	public override void KeyStroke(in InputKeyStroke key)
	{
		base.KeyStroke(in key);
		bool addrange = (key.Modifier & InputKeys.Shift) != 0;
		bool add = (key.Modifier & InputKeys.Control) != 0;
		if (key.Pressed)
		{
			switch (key.Key)
			{
			case InputKeys.Up:
				SelectNextNode(-1, add, addrange);
				return;
			case InputKeys.Down:
				SelectNextNode(1, add, addrange);
				return;
			case InputKeys.Left:
				SetNodeExpanded(SelectedNode, expanded: false);
				return;
			case InputKeys.Right:
				SetNodeExpanded(SelectedNode, expanded: true);
				return;
			}
		}
		char c = key.Char;
		if (!char.IsControl(c))
		{
			string text = c.ToString();
			int startIndex = Math.Max(GetSelectedIndex() + 1, 0);
			UITreeNode uITreeNode = FindNode(text, startIndex);
			if (uITreeNode != null)
			{
				SelectNode(uITreeNode);
				EnsureSelectionVisible();
			}
		}
	}

	public void EnsureSelectionVisible()
	{
		UITreeNode selectedNode = SelectedNode;
		if (selectedNode == null)
		{
			ScrollIntoView(Vector2.Zero, Vector2.Zero);
			return;
		}
		for (UITreeNode parentNode = selectedNode.ParentNode; parentNode != null; parentNode = parentNode.ParentNode)
		{
			parentNode.SetExpanded(expanded: true);
		}
		List<UIControl> children = ContentArea.Children;
		float num = ((children == null) ? NodeHeight : 0f);
		if (children != null)
		{
			Vector3 designPosition = new Vector3(TreePadding, 0f);
			foreach (UIControl item in children)
			{
				if (item != null)
				{
					item.SetDesignPosition(designPosition);
					float num2 = item.Size.Y + NodeSpacing;
					designPosition.Y += num2;
					num += num2;
				}
			}
		}
		Vector3 designSize = ContentArea.DesignSize;
		Vector3 vector = new Vector3(Size.X, num + TreePadding.Y * 2f, designSize.Z);
		if (vector != designSize)
		{
			ContentArea.SetDesignSize(vector);
			UpdateScrollBars();
		}
		float num3 = selectedNode.Position.Y;
		for (UITreeNode parentNode = selectedNode.ParentNode; parentNode != null; parentNode = parentNode.ParentNode)
		{
			num3 += parentNode.Position.Y + parentNode.CollapsedHeight;
		}
		ScrollIntoView(new Vector2(0f, num3), new Vector2(0f, num3 + NodeHeight));
	}
}
