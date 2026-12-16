using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class PlayerMainbarToolsPage : PlayerMainbarPage
{
	public class ListItemControl : UIControl
	{
		public PlayerItem Item;

		public UIListboxItem ListboxItem;

		public PlayerItemIcon Icon;

		public UIText NameText;

		public ListItemControl(PlayerItem item, float tileSize)
		{
			Item = item;
			SetDesignSize(180f, tileSize + 2f);
			Anchor = UIAnchor.All;
			Icon = new PlayerItemIcon(item, tileSize);
			Icon.SetDesignPosition(2f, 1f);
			Add(Icon);
			NameText = new UIText(item.Name);
			NameText.SetDesignSize(140f, 20f);
			NameText.SetDesignPosition(40f, 7f);
			NameText.Anchor = UIAnchor.All;
			NameText.TextAutoEllipsis = true;
			NameText.TextShadow = true;
			Add(NameText);
			ListboxItem = new UIListboxItem(this);
		}
	}

	public List<PlayerItem> AllItems = new List<PlayerItem>();

	public List<PlayerItem> VisItems = new List<PlayerItem>();

	public SimpleCache<PlayerItem, ListItemControl> ItemControls = new SimpleCache<PlayerItem, ListItemControl>();

	public UIControl ListPanel;

	public UIListbox Listbox;

	public UIText ListHeader;

	public UIText ListFooter;

	public UIControl InfoPanel;

	public UIControl InfoIcon;

	public UIText InfoName;

	public UIText InfoCategory;

	public UIText InfoDescription;

	public float TileSize = 32f;

	public PlayerMainbarToolsPage(PlayerUI ui)
		: base(ui, "Tools", 400)
	{
		Vector3 designSize = DesignSize;
		ListPanel = new UIControl();
		ListPanel.SetDesignPosition(0f, 0f);
		ListPanel.SetDesignSize(180f, designSize.Y);
		ListPanel.Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		Add(ListPanel);
		Listbox = new UIListbox();
		Listbox.SetDesignPosition(0f, 34f);
		Listbox.SetDesignSize(180f, designSize.Y - 68f);
		Listbox.Anchor = UIAnchor.All;
		Listbox.ItemSize = new Vector2(0f, TileSize + 2f);
		Listbox.ItemSpacing = new Vector2(0f, 0f);
		Listbox.CaptureKeyStrokes = false;
		Listbox.OnSelectedItemChanged += Listbox_OnSelectedItemChanged;
		Listbox.OnDragBegin += Listbox_OnDragBegin;
		Listbox.OnDragContinue += Listbox_OnDragContinue;
		Listbox.OnDragEnd += Listbox_OnDragEnd;
		ListPanel.Add(Listbox);
		ListHeader = new UIText("All Items");
		ListHeader.SetDesignPosition(10f, 10f);
		ListHeader.SetDesignSize(160f, 20f);
		ListHeader.Anchor = UIAnchor.Left | UIAnchor.Top;
		ListHeader.ForeColour = new ColourF(1f, 1f, 1f, 0.3f);
		ListPanel.Add(ListHeader);
		ListFooter = new UIText("Drag to equip in the hotbar");
		ListFooter.SetDesignPosition(10f, designSize.Y - 25f);
		ListFooter.SetDesignSize(160f, 20f);
		ListFooter.Anchor = UIAnchor.Left | UIAnchor.Bottom;
		ListFooter.ForeColour = new ColourF(1f, 1f, 1f, 0.3f);
		ListPanel.Add(ListFooter);
		InfoPanel = new UIControl();
		InfoPanel.SetDesignPosition(180f, 0f);
		InfoPanel.SetDesignSize(designSize.X - 180f, designSize.Y);
		InfoPanel.Anchor = UIAnchor.All;
		InfoPanel.DrawBacking = true;
		InfoPanel.BackColour = new ColourF(0f, 0f, 0f, 0.2f);
		Add(InfoPanel);
		InfoIcon = new UIControl();
		InfoIcon.SetDesignPosition(10f, 35f);
		InfoIcon.SetDesignSize(TileSize, TileSize);
		InfoPanel.Add(InfoIcon);
		InfoName = new UIText();
		InfoName.SetDesignPosition(50f, 35f);
		InfoName.SetDesignSize(160f, 20f);
		InfoName.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		InfoName.TextAutoEllipsis = true;
		InfoName.TextShadow = true;
		InfoPanel.Add(InfoName);
		InfoCategory = new UIText();
		InfoCategory.SetDesignPosition(50f, 51f);
		InfoCategory.SetDesignSize(160f, 20f);
		InfoCategory.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		InfoCategory.TextAutoEllipsis = true;
		InfoCategory.ForeColour = new ColourF(1f, 1f, 1f, 0.3f);
		InfoPanel.Add(InfoCategory);
		InfoDescription = new UIText();
		InfoDescription.SetDesignPosition(10f, 90f);
		InfoDescription.SetDesignSize(200f, 200f);
		InfoDescription.Anchor = UIAnchor.Left | UIAnchor.Right | UIAnchor.Top;
		InfoDescription.TextWrap = true;
		InfoDescription.TextAutoEllipsis = true;
		InfoPanel.Add(InfoDescription);
		UpdateItems();
	}

	public void UpdateItems()
	{
		AllItems.Clear();
		VisItems.Clear();
		Player.GetToolboxItems(AllItems);
		ItemControls.BeginFrame();
		Listbox.ClearItems();
		foreach (PlayerItem allItem in AllItems)
		{
			VisItems.Add(allItem);
		}
		VisItems.Sort((PlayerItem a, PlayerItem b) => a.Name.CompareTo(b.Name));
		foreach (PlayerItem visItem in VisItems)
		{
			PlayerItem key = visItem;
			if (!ItemControls.TryGet(in key, out var val))
			{
				val = new ListItemControl(key, TileSize);
				ItemControls.Create(in key, in val);
			}
			Listbox.AddItem(val.ListboxItem, dolayout: false);
		}
		Listbox.LayoutItems();
	}

	private void Listbox_OnSelectedItemChanged(UIControl control)
	{
		InfoIcon.ClearChildren();
		PlayerItem playerItem = (Listbox.SelectedValue as ListItemControl)?.Item;
		if (playerItem != null)
		{
			InfoIcon.Add(new PlayerItemIcon(playerItem, TileSize));
			InfoName.SetText(playerItem.Name);
			InfoCategory.SetText(playerItem.Category);
			InfoDescription.SetText(playerItem.Description);
			if (playerItem is PlayerTool playerTool)
			{
				if (Player.CurrentTool != playerTool)
				{
					Player.EquipTool(playerTool);
				}
			}
			else
			{
				Player.EquipTool((PlayerTool)null);
			}
		}
		else
		{
			InfoName.SetText("");
			InfoCategory.SetText("");
			InfoDescription.SetText("");
			Player.EquipTool((PlayerTool)null);
		}
	}

	private void Listbox_OnDragBegin(UIControl control)
	{
		PlayerUI.DragItemBegin((Listbox.GetHoveredItem()?.Value as ListItemControl)?.Item);
	}

	private void Listbox_OnDragContinue(UIControl control)
	{
		PlayerUI.DragItemContinue(Listbox);
	}

	private void Listbox_OnDragEnd(UIControl control)
	{
		PlayerUI.DragItemEnd();
	}
}
