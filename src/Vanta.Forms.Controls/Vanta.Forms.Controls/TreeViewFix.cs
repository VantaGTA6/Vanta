using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Vanta.Forms.Controls;

public class TreeViewFix : TreeView
{
	public List<TreeNode> SelectedNodes = new List<TreeNode>();

	private Brush HighlightBrush;

	private Brush BackgroundBrush;

	public TreeViewFix()
	{
		DrawMode = TreeViewDrawMode.OwnerDrawText;
	}

	public void ClearNodes()
	{
		Nodes.Clear();
		SelectedNodes.Clear();
	}

	public void SetSelectedNodes(IEnumerable<TreeNode> nodes)
	{
		if (SelectedNodes.Count == 0 && (nodes == null || nodes.Count() == 0))
		{
			return;
		}
		ClearSelectedNodes();
		if (nodes != null)
		{
			SelectedNodes.AddRange(nodes);
			foreach (TreeNode selectedNode in SelectedNodes)
			{
				SetNodeHighlighted(selectedNode, highlighted: true);
			}
		}
		OnAfterSelect(new TreeViewEventArgs(null));
	}

	private void ClearSelectedNodes()
	{
		foreach (TreeNode selectedNode in SelectedNodes)
		{
			SetNodeHighlighted(selectedNode, highlighted: false);
		}
		SelectedNodes.Clear();
	}

	private void SetNodeHighlighted(TreeNode node, bool highlighted)
	{
		if (node != null)
		{
			node.BackColor = (highlighted ? SystemColors.Highlight : Color.Empty);
			node.ForeColor = (highlighted ? SystemColors.HighlightText : Color.Empty);
		}
	}

	private void SelectOrDeselect(TreeNode n)
	{
		bool flag = 1 != 0 && (Control.ModifierKeys & Keys.Control) > Keys.None;
		bool flag2 = 1 != 0 && (Control.ModifierKeys & Keys.Shift) > Keys.None;
		if (flag)
		{
			if (SelectedNodes.Contains(n))
			{
				SetNodeHighlighted(n, highlighted: false);
				SelectedNodes.Remove(n);
			}
			else
			{
				SelectedNodes.Add(n);
			}
		}
		else if (flag2)
		{
			TreeNode treeNode = ((SelectedNodes.Count == 0) ? null : SelectedNodes[SelectedNodes.Count - 1]);
			TreeNode treeNode2 = treeNode?.Parent;
			if (treeNode2 == null || treeNode2 != n?.Parent)
			{
				if (!SelectedNodes.Contains(n))
				{
					SelectedNodes.Add(n);
				}
			}
			else
			{
				bool flag3 = false;
				ClearSelectedNodes();
				foreach (TreeNode node in treeNode2.Nodes)
				{
					if (flag3)
					{
						SelectedNodes.Add(node);
					}
					if (node == treeNode)
					{
						if (flag3)
						{
							break;
						}
						flag3 = true;
						SelectedNodes.Add(node);
					}
					if (node == n)
					{
						if (flag3)
						{
							break;
						}
						flag3 = true;
						SelectedNodes.Add(node);
					}
				}
			}
		}
		else
		{
			ClearSelectedNodes();
			SelectedNodes.Add(n);
		}
		if (SelectedNodes.Count <= 0)
		{
			return;
		}
		TreeNode selectedNode = SelectedNode;
		bool flag4 = false;
		foreach (TreeNode selectedNode2 in SelectedNodes)
		{
			SetNodeHighlighted(selectedNode2, highlighted: true);
			if (selectedNode2 == selectedNode)
			{
				flag4 = true;
			}
		}
		if (!flag4)
		{
			SetNodeHighlighted(selectedNode, highlighted: false);
		}
	}

	protected override void OnDrawNode(DrawTreeNodeEventArgs e)
	{
		if (HighlightBrush == null)
		{
			HighlightBrush = new SolidBrush(SystemColors.Highlight);
		}
		if (BackgroundBrush == null)
		{
			BackgroundBrush = new SolidBrush(BackColor);
		}
		bool flag = e.Node.BackColor != Color.Empty;
		Color foreColor = (flag ? e.Node.ForeColor : ForeColor);
		Brush brush = (flag ? HighlightBrush : BackgroundBrush);
		Rectangle bounds = e.Node.Bounds;
		if (e.Node.IsSelected)
		{
			e.Graphics.FillRectangle(brush, bounds);
			e.Graphics.DrawRectangle(SystemPens.Highlight, new Rectangle(bounds.X, bounds.Y, bounds.Width, bounds.Height - 1));
		}
		else if (flag)
		{
			e.Graphics.FillRectangle(brush, bounds);
		}
		TextRenderer.DrawText(e.Graphics, e.Node.Text, e.Node.TreeView.Font, bounds, foreColor);
	}

	protected override void OnAfterSelect(TreeViewEventArgs e)
	{
		if (e.Node != null)
		{
			SelectOrDeselect(e.Node);
		}
		base.OnAfterSelect(e);
	}

	protected override void OnNodeMouseClick(TreeNodeMouseClickEventArgs e)
	{
		if (e.Node == SelectedNode)
		{
			OnAfterSelect(new TreeViewEventArgs(e.Node));
		}
		base.OnNodeMouseClick(e);
	}
}
