using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerMainbar : UISizebox
{
	public Player Player;

	public PlayerUI PlayerUI;

	public UITabManager<PlayerMainbarPage> TabManager;

	public PlayerMainbarHierarchyPage HierarchyPage;

	public PlayerMainbarObjectsPage ObjectsPage;

	public PlayerMainbarMaterialsPage MaterialsPage;

	public PlayerMainbarToolsPage ToolsPage;

	public UIButton CloseButton;

	public PlayerMainbar(PlayerUI ui, PlayerUICreateOptions createOpt)
	{
		PlayerUI = ui;
		Player = ui.Player;
		SetDesignSize(410f, 1080f);
		SetDesignPosition(0f, 0f);
		Anchor = UIAnchor.Manual;
		MinimumSize.X = 300f;
		MaximumSize.X = 10000f;
		AllowedResizeDirs = UIAnchor.Right;
		HandleSizeLeft = 5f;
		HandleSizeRight = 5f;
		ClipMouse = false;
		CanMove = false;
		DrawBacking = true;
		BackColour = new ColourF(0.02f, 0.02f, 0.03f, 0.85f);
		GradColourX = new ColourF(0f, 0f, 0f, -0.1f);
		CloseButton = new UIButton(UIIcons.CloseButton.Default, UITextureMode.DistanceField);
		CloseButton.Anchor = UIAnchor.Right | UIAnchor.Top;
		CloseButton.SetDesignPosition(DesignSize.X - 18f, 4f);
		CloseButton.OnClick += CloseButton_OnClick;
		Add(CloseButton);
		TabManager = new UITabManager<PlayerMainbarPage>(this, tabStripVertical: true);
		TabManager.TabStripAnchor = UIAnchor.Right | UIAnchor.Top;
		TabManager.TabStripPos = new Vector2(410f, 25f);
		TabManager.CreateTabStrip();
		if ((createOpt & PlayerUICreateOptions.MainbarHierarchy) != PlayerUICreateOptions.None)
		{
			HierarchyPage = new PlayerMainbarHierarchyPage(ui, createOpt);
			TabManager.AddPage(HierarchyPage, updateTabs: false);
		}
		if ((createOpt & PlayerUICreateOptions.MainbarObjects) != PlayerUICreateOptions.None)
		{
			ObjectsPage = new PlayerMainbarObjectsPage(ui);
			TabManager.AddPage(ObjectsPage, updateTabs: false);
		}
		if ((createOpt & PlayerUICreateOptions.MainbarMaterials) != PlayerUICreateOptions.None)
		{
			MaterialsPage = new PlayerMainbarMaterialsPage(ui);
			TabManager.AddPage(MaterialsPage, updateTabs: false);
		}
		if ((createOpt & PlayerUICreateOptions.MainbarTools) != PlayerUICreateOptions.None)
		{
			ToolsPage = new PlayerMainbarToolsPage(ui);
			TabManager.AddPage(ToolsPage, updateTabs: false);
		}
		TabManager.UpdateTabs();
		LoadSizeState("UI.Mainbar.Size", loadWidth: true, loadHeight: false);
	}

	public override void AnchorManually()
	{
		Vector3 size = Size;
		size.Y = Parent.Size.Y;
		SetSize(size);
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		UISidePanels.Fit(this, Player.GetEditor()?.EditorUI?.Sidebar, rightPanelKeeps: false);
	}

	private void CloseButton_OnClick(UIControl control, int button)
	{
		PlayerUI?.Menu?.Hide();
	}
}
