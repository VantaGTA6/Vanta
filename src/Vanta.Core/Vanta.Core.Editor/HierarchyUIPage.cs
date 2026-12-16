using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Editor;

public class HierarchyUIPage : UIControl, UITabPage
{
	public HierarchyUI Hierarchy;

	public UITreeView Tree;

	public Dictionary<object, UITreeNode> ObjectNodes = new Dictionary<object, UITreeNode>();

	public Dictionary<string, UITreeNode> GroupNodes = new Dictionary<string, UITreeNode>();

	public List<UITreeNode> SelectNodes = new List<UITreeNode>();

	public string TabText { get; set; }

	public int TabOrder { get; set; }

	public HierarchyUIPage(HierarchyUI ui, string tabText, int tabOrder)
	{
		Hierarchy = ui;
		TabText = tabText;
		TabOrder = tabOrder;
		SetDesignSize(400f, 1000f);
		Anchor = UIAnchor.All;
	}

	public void CreateTree()
	{
		Tree = new UITreeView(animate: false);
		Tree.SetDesignPosition(5f, 25f);
		Tree.SetDesignSize(390f, 975f);
		Tree.Anchor = UIAnchor.All;
		Add(Tree);
	}

	public void CreateWIPLabel()
	{
		UIText uIText = new UIText("[ WORK IN PROGRESS ]", autosize: true);
		uIText.SetDesignPosition(5f, 0f);
		Add(uIText);
	}

	public UIButton CreateRefreshButton()
	{
		UIButton uIButton = new UIButton(UIIcons.RefreshButton.Default, UITextureMode.DistanceField);
		uIButton.SetDesignPosition(370f, 2f);
		uIButton.Anchor = UIAnchor.Right | UIAnchor.Top;
		uIButton.ToolTipText = "Refresh";
		Add(uIButton);
		return uIButton;
	}

	public virtual UIButton AddGoToButton(UITreeNode node, object tag)
	{
		UIButton uIButton = node.AddColumnButton(UIIcons.GoButton.Default, "Go To");
		uIButton.Tag = tag;
		return uIButton;
	}

	public virtual UIButton AddVisButton(UITreeNode node, bool enabled)
	{
		if (node == null)
		{
			return null;
		}
		UIButton uIButton = node.AddColumnButton(UIIcons.EyeButton.Default, "Toggle Visibility");
		uIButton.Tag = node.Tag;
		SetVisButtonEnabled(uIButton, enabled);
		return uIButton;
	}

	public void SetVisButtonEnabled(UIButton btn, bool enabled)
	{
		if (btn != null)
		{
			btn.ClickAnimColour.OffColour.Alpha = (enabled ? 0.5f : 0.2f);
			btn.ClickAnimColour.OnColour.Alpha = (enabled ? 0.7f : 0.4f);
		}
	}

	public void ToggleObjectVis(BaseObject obj, UIButton button)
	{
		if (obj != null)
		{
			obj.SetEnabled(!obj.Enabled);
			SetVisButtonEnabled(button, obj.Enabled);
		}
	}

	public void ToggleObjectVis(UIControl visButton)
	{
		ToggleObjectVis(visButton?.Tag as BaseObject, visButton as UIButton);
	}

	public void GoToEntity(Entity ent)
	{
		if (ent == null)
		{
			return;
		}
		Player player = Hierarchy?.Player;
		if (player == null)
		{
			return;
		}
		Camera camera = player.Camera;
		if (camera != null)
		{
			Piece piece = ent.Piece;
			Vector3 viewDirection = camera.ViewDirection;
			float num = 1f;
			float num2 = piece?.BoundingBox.Size.Length() ?? ent.BoundingBox.Size.Length();
			if (num2 == 0f)
			{
				num2 = ent.LodDistMin + (ent.LodDistMax - ent.LodDistMin) * 0.25f;
			}
			if (num2 == 0f)
			{
				num2 = 1f;
			}
			Vector3 position = ((piece != null) ? (ent.Position + ent.Orientation.Multiply(piece.BoundingBox.Center)) : ent.Position) - viewDirection * (num2 * num);
			player.TeleportTo(position);
		}
	}

	public void ShowSidebarIfNotVisible()
	{
		EditorSidebar editorSidebar = Hierarchy?.Editor?.EditorUI?.Sidebar;
		if (editorSidebar != null && !editorSidebar.Visible)
		{
			editorSidebar.ShowPage("Item");
		}
	}
}
