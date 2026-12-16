using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UITreeNode : UIControl
{
	public UITreeView TreeView;

	public UITreeNode ParentNode;

	public object Value;

	public int Depth;

	public bool Selected;

	public bool NodeHovered;

	public bool Expanded;

	public float ExpandAnimValue;

	public float CollapsedHeight;

	public float ArrowIndent;

	public float ContentIndent;

	public bool CanSelect = true;

	public bool ExpandOnClick;

	public UIControl Highlighter;

	public UIControl ExpandArrow;

	public UIControl Icon;

	public UIText Text;

	public UIControl CustomControl;

	public UIButton[] ColumnButtons;

	public UIControl ChildWrapper;

	public List<UITreeNode> ChildNodes;

	public string TextString => Text?.Text ?? "";

	public bool HasChildNodes
	{
		get
		{
			List<UITreeNode> childNodes = ChildNodes;
			if (childNodes == null)
			{
				return false;
			}
			return childNodes.Count > 0;
		}
	}

	public UITreeNode(UITreeView treeView, UITreeNode parentNode, object val)
	{
		TreeView = treeView;
		ParentNode = parentNode;
		Value = val;
		Depth = ((parentNode != null) ? (parentNode.Depth + 1) : 0);
		Highlighter = new UIControl();
		Add(Highlighter);
		if (val is UIControl uIControl)
		{
			CustomControl = uIControl;
			CollapsedHeight = uIControl.Size.Y;
			SetDesignSize(treeView.NodeWidth, CollapsedHeight);
			Add(CustomControl);
		}
		else
		{
			CollapsedHeight = treeView.NodeHeight;
			SetDesignSize(treeView.NodeWidth, CollapsedHeight);
			string text = (val as string) ?? val?.ToString() ?? "null";
			Text = new UIText(text);
			Text.TextAutoEllipsis = true;
			Add(Text);
		}
		AnchorChildren();
	}

	public override void AnchorChildren()
	{
		bool flag = Icon != null;
		float nodeIconTotalWidth = TreeView.NodeIconTotalWidth;
		float num = TreeView.NodeArrowTotalWidth * (float)(Depth + 1);
		float num2 = num + TreeView.NodeTextXOffset + (flag ? nodeIconTotalWidth : 0f);
		int num3 = ColumnButtons?.Length ?? 0;
		float num4 = nodeIconTotalWidth;
		float num5 = num4 * (float)num3 + 5f;
		float x = MathF.Max(Size.X - num2 - num5, 10f);
		ArrowIndent = num;
		ContentIndent = num2;
		if (Highlighter != null)
		{
			Highlighter.SetDesignSize(Size.X, CollapsedHeight);
		}
		_ = ExpandArrow;
		if (Text != null)
		{
			Text.SetDesignSize(x, TreeView.NodeHeight - TreeView.NodeTextYOffset);
			Text.SetDesignPosition(num2, TreeView.NodeTextYOffset);
		}
		if (CustomControl != null)
		{
			CustomControl.SetDesignSize(x, CustomControl.Size.Y);
			CustomControl.SetDesignPosition(num2, 0f);
		}
		if (ColumnButtons == null)
		{
			return;
		}
		float num6 = Math.Max(0f, Size.X - num5);
		int num7 = 3;
		for (int i = 0; i < ColumnButtons.Length; i++)
		{
			UIButton uIButton = ColumnButtons[i];
			if (uIButton != null)
			{
				uIButton.SetDesignPosition(num6, num7);
				num6 += num4;
			}
		}
	}

	public UIButton AddColumnButton(Texture icon, string text)
	{
		UIButton item = ((icon != null) ? new UIButton(icon, UITextureMode.DistanceField) : new UIButton(text));
		if (icon != null)
		{
			item.ToolTipText = text;
		}
		if (item.FocusAnimColour != null)
		{
			item.FocusAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0f);
		}
		ArrayUtil.Append(ref ColumnButtons, in item);
		Add(item);
		AnchorChildren();
		return item;
	}

	public void AddChildNode(UITreeNode node)
	{
		if (node != null)
		{
			if (ChildNodes == null)
			{
				ChildNodes = new List<UITreeNode>();
			}
			ChildNodes.Add(node);
			node.ParentNode = this;
			EnsureExpandArrow();
			EnsureChildWrapper();
			ChildWrapper?.Add(node);
		}
	}

	public void RemoveChildNode(UITreeNode node)
	{
		if (node != null && ChildNodes != null)
		{
			ChildNodes.Remove(node);
			node.ParentNode = null;
			EnsureExpandArrow();
			EnsureChildWrapper();
			ChildWrapper?.Remove(node);
		}
	}

	public void ClearChildNodes(bool update = true)
	{
		ChildNodes?.Clear();
		ChildWrapper?.ClearChildren();
		if (update)
		{
			EnsureExpandArrow();
			EnsureChildWrapper();
		}
	}

	public void EnsureChildWrapper()
	{
		List<UITreeNode> childNodes = ChildNodes;
		int num;
		if (childNodes == null)
		{
			num = 0;
		}
		else
		{
			num = ((childNodes.Count > 0) ? 1 : 0);
			if (num != 0)
			{
				goto IL_0033;
			}
		}
		if (ChildWrapper != null)
		{
			Remove(ChildWrapper);
			ChildWrapper = null;
		}
		goto IL_0033;
		IL_0033:
		if (num != 0 && ChildWrapper == null)
		{
			ChildWrapper = new UIControl();
			ChildWrapper.SetDesignPosition(0f, CollapsedHeight);
			ChildWrapper.SetDesignSize(TreeView.NodeWidth, TreeView.NodeHeight);
			ChildWrapper.ClipChildren = true;
			Add(ChildWrapper);
		}
	}

	public void EnsureExpandArrow()
	{
		List<UITreeNode> childNodes = ChildNodes;
		int num;
		if (childNodes == null)
		{
			num = 0;
		}
		else
		{
			num = ((childNodes.Count > 0) ? 1 : 0);
			if (num != 0)
			{
				goto IL_0033;
			}
		}
		if (ExpandArrow != null)
		{
			Remove(ExpandArrow);
			ExpandArrow = null;
		}
		goto IL_0033;
		IL_0033:
		if (num != 0 && ExpandArrow == null)
		{
			ExpandArrow = new UIControl();
			ExpandArrow.Texture = UIIcons.DropdownArrow.Down;
			ExpandArrow.TextureMode = UITextureMode.DistanceField;
			ExpandArrow.DrawBacking = true;
			ExpandArrow.BackColour = new ColourF(1f, 1f, 1f, 1f);
			ExpandArrow.SetDesignSize(14f, 14f);
			ExpandArrow.SetDesignPosition(3f + (float)Depth * TreeView.NodeArrowTotalWidth, 1f);
			ExpandArrow.SetRotationDeg((!Expanded) ? (-90) : 0, new Vector2(7f, 8f));
			Add(ExpandArrow);
		}
	}

	public void SetNodeHovered(bool hovered)
	{
		NodeHovered = hovered;
		UpdateColours();
	}

	public void SetSelected(bool selected)
	{
		Selected = selected;
		UpdateColours();
	}

	public void SetExpanded(bool expanded)
	{
		Expanded = expanded;
		ExpandAnimValue = (expanded ? 1 : 0);
		UpdateExpandArrowAngle();
		Vector3 size = new Vector3(TreeView.NodeWidth, CollapsedHeight, Size.Z);
		if (expanded && ChildNodes != null)
		{
			Vector3 zero = Vector3.Zero;
			foreach (UITreeNode childNode in ChildNodes)
			{
				if (childNode != null)
				{
					childNode.SetDesignPosition(zero);
					zero.Y += childNode.Size.Y + TreeView.NodeSpacing;
				}
			}
			float num = zero.Y * ExpandAnimValue;
			if (ChildWrapper != null)
			{
				ChildWrapper.SetDesignSize(TreeView.NodeWidth, num);
				ChildWrapper.Visible = true;
			}
			size.Y += num;
			SetSize(size);
		}
		else if (!expanded)
		{
			SetSize(size);
			if (ChildWrapper != null)
			{
				ChildWrapper.Visible = false;
			}
		}
	}

	public void UpdateExpandArrowAngle()
	{
		ExpandArrow?.SetRotationDeg(-90f + ExpandAnimValue * 90f, new Vector2(7f, 8f));
	}

	public void RecurseThreadSync(float viewmin, float viewmax, float mouseY, ref Vector3 nodePos, ref UITreeNode hovered)
	{
		SetDesignPosition(nodePos);
		if (nodePos.Y > viewmax)
		{
			Visible = false;
			nodePos.Y += Size.Y + TreeView.NodeSpacing;
			return;
		}
		if (mouseY >= nodePos.Y && mouseY <= nodePos.Y + TreeView.NodeHeight)
		{
			hovered = this;
		}
		Vector3 size = new Vector3(TreeView.NodeWidth, CollapsedHeight, Size.Z);
		if (Expanded && ExpandAnimValue < 1f)
		{
			ExpandAnimValue = MathF.Min(1f, ExpandAnimValue + TreeView.ExpandAnimElapsed);
			UpdateExpandArrowAngle();
		}
		if (!Expanded && ExpandAnimValue > 0f)
		{
			ExpandAnimValue = MathF.Max(0f, ExpandAnimValue - TreeView.ExpandAnimElapsed);
			UpdateExpandArrowAngle();
		}
		if (ExpandAnimValue == 0f || ChildWrapper == null || ChildNodes == null || ChildNodes.Count == 0)
		{
			if (ChildWrapper != null)
			{
				ChildWrapper.Visible = false;
			}
			SetSize(size);
			Visible = nodePos.Y <= viewmax && nodePos.Y + size.Y >= viewmin;
			nodePos.Y += size.Y + TreeView.NodeSpacing;
			return;
		}
		float num = nodePos.Y + CollapsedHeight;
		float viewmin2 = viewmin - num;
		float viewmax2 = viewmax - num;
		float mouseY2 = mouseY - num;
		Vector3 nodePos2 = Vector3.Zero;
		foreach (UITreeNode childNode in ChildNodes)
		{
			childNode?.RecurseThreadSync(viewmin2, viewmax2, mouseY2, ref nodePos2, ref hovered);
		}
		float num2 = nodePos2.Y * ExpandAnimValue;
		if (ChildWrapper != null)
		{
			ChildWrapper.SetDesignSize(TreeView.NodeWidth, num2);
			ChildWrapper.Visible = true;
		}
		size.Y += num2;
		SetSize(size);
		Visible = nodePos.Y <= viewmax && nodePos.Y + size.Y >= viewmin;
		nodePos.Y += size.Y + TreeView.NodeSpacing;
	}

	public void UpdateColours()
	{
		if (Highlighter != null)
		{
			ColourF backColour;
			if (Selected)
			{
				backColour = UITreeView.SelectionColour;
			}
			else
			{
				backColour = (NodeHovered ? UITreeView.HoverColour : new ColourF(0));
			}
			Highlighter.DrawBacking = Selected || NodeHovered;
			Highlighter.BackColour = backColour;
		}
	}

	public Vector2 GetTreePosition()
	{
		Vector2 result = Position.XY();
		for (UITreeNode parentNode = ParentNode; parentNode != null; parentNode = parentNode.ParentNode)
		{
			result += parentNode.Position.XY();
		}
		return result;
	}

	public override string ToString()
	{
		string textString = TextString;
		if (!string.IsNullOrEmpty(textString))
		{
			return textString;
		}
		return base.ToString();
	}
}
