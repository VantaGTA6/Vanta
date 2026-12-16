using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UINodeGraphAddPopup : UIPopupMenu
{
	public UINodeGraph Graph;

	public UITextEdit SearchText;

	public UITreeView ResultsTree;

	public Dictionary<string, NodeAppOpDef> DefsDict = new Dictionary<string, NodeAppOpDef>();

	public List<UITreeNode> SortedDefNodes = new List<UITreeNode>();

	public Dictionary<string, UITreeNode> CategoryNodes = new Dictionary<string, UITreeNode>();

	public List<string> SortedCategories = new List<string>();

	public UINodeSocket ConnectContext;

	public bool ConnectMove;

	public bool ConnectInProcess;

	public UINodeGraphAddPopup(UINodeGraph graph)
	{
		Graph = graph;
		ItemContainer.SetDesignSize(300f, 0f);
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(300f, 20f);
		SearchText = new UITextEdit();
		SearchText.SetDesignSize(300f, 20f);
		SearchText.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		SearchText.OnTextChanged += SearchText_OnTextChanged;
		uIControl.Add(SearchText);
		AddItem(uIControl);
		ResultsTree = new UITreeView();
		ResultsTree.SetDesignSize(300f, 300f);
		ResultsTree.EnableMultipleSelection = false;
		ResultsTree.OnNodeSelected += ResultsTree_OnNodeSelected;
		AddItem(ResultsTree);
		CustomPopupFocus = SearchText;
	}

	private void SearchText_OnTextChanged(UIControl control)
	{
		BuildTree();
	}

	public void LoadOpDefs()
	{
		SortedDefNodes.Clear();
		CategoryNodes.Clear();
		SortedCategories.Clear();
		DefsDict.Clear();
		NodeAppOpDef[] array = Graph?.OpDefs;
		if (array != null)
		{
			NodeAppOpDef[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				NodeAppOpDef value = array2[i];
				string name = value.Name;
				NodeAppOpType type = value.Type;
				string text = type.ToString();
				string description = value.Description;
				string category = value.Category;
				if (!CategoryNodes.TryGetValue(category, out var value2))
				{
					value2 = new UITreeNode(ResultsTree, null, category);
					value2.CanSelect = false;
					value2.ExpandOnClick = true;
					CategoryNodes[category] = value2;
					SortedCategories.Add(category);
				}
				UITreeNode uITreeNode = new UITreeNode(ResultsTree, value2, name);
				uITreeNode.Tag = text;
				uITreeNode.Text.ToolTipText = description;
				uITreeNode.Text.TextAutoEllipsis = false;
				SortedDefNodes.Add(uITreeNode);
				DefsDict[text] = value;
			}
		}
		SortedCategories.Sort();
		SortedDefNodes.Sort((UITreeNode a, UITreeNode b) => a.TextString.CompareTo(b.TextString));
		BuildTree();
	}

	private void BuildTree()
	{
		string text = SearchText.Text;
		bool flag = !string.IsNullOrEmpty(text);
		UINodeSocket connectContext = ConnectContext;
		bool valueOrDefault = ((!ConnectMove) ? connectContext?.IsOutput : connectContext?.IsInput) == true;
		BaseFieldType type = connectContext?.Type ?? BaseFieldType.None;
		bool expanded = flag || connectContext != null;
		ResultsTree.ClearNodes();
		foreach (KeyValuePair<string, UITreeNode> categoryNode in CategoryNodes)
		{
			categoryNode.Value?.ClearChildNodes(update: false);
		}
		foreach (UITreeNode sortedDefNode in SortedDefNodes)
		{
			string textString = sortedDefNode.TextString;
			if (string.IsNullOrEmpty(textString) || (flag && !textString.Contains(text, StringComparison.InvariantCultureIgnoreCase)))
			{
				continue;
			}
			if (connectContext != null && sortedDefNode?.Tag is string key && DefsDict.TryGetValue(key, out var value))
			{
				if (valueOrDefault)
				{
					if (value.CompatibleInput(type) < 0)
					{
						continue;
					}
				}
				else if (!value.CompatibleOutput(type))
				{
					continue;
				}
			}
			UITreeNode parentNode = sortedDefNode.ParentNode;
			if (parentNode != null)
			{
				sortedDefNode.SetSelected(selected: false);
				parentNode.AddChildNode(sortedDefNode);
			}
		}
		foreach (string sortedCategory in SortedCategories)
		{
			CategoryNodes.TryGetValue(sortedCategory, out var value2);
			if (value2 != null)
			{
				List<UITreeNode> childNodes = value2.ChildNodes;
				if (childNodes != null && childNodes.Count > 0)
				{
					value2.SetSelected(selected: false);
					value2.SetExpanded(expanded);
					ResultsTree.AddNode(null, value2);
				}
			}
		}
	}

	private void ResultsTree_OnNodeSelected(UIControl control)
	{
		string text = ResultsTree.SelectedNode?.Tag as string;
		if (!string.IsNullOrEmpty(text))
		{
			UINodeSocket connectContext = ConnectContext;
			bool connectMove = ConnectMove;
			ConnectInProcess = true;
			HidePopup();
			ConnectInProcess = false;
			if (Graph != null)
			{
				Vector2 graphPosition = Graph.GetGraphPosition(in PopupPosition);
				Graph.CreateNode(text, graphPosition, select: true, canUndo: true, connectContext, connectMove);
				Graph.DragConnectionPreview.Visible = false;
			}
		}
	}

	public void ShowAddPopup(UINodeSocket context = null, bool move = false, bool underMouse = true)
	{
		bool num = ConnectContext != context || ConnectMove != move;
		ConnectContext = context;
		ConnectMove = move;
		if (num)
		{
			BuildTree();
		}
		if (underMouse)
		{
			ShowPopupUnderMouse();
		}
		else
		{
			ShowPopup();
		}
	}

	public override void HidePopup()
	{
		base.HidePopup();
		if (!ConnectInProcess && ConnectContext != null)
		{
			ConnectContext.UpdateConnectionLines();
			ConnectContext.UpdateTexture();
			if (Graph != null)
			{
				Graph.DragConnectionPreview.Visible = false;
			}
		}
	}
}
