using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerHotbar : UIControl
{
	public class SlotButton : UIButton
	{
		public int SlotID;

		public PlayerHotbar Hotbar;

		public UIControl Highlight;

		public SlotButton(int id, PlayerHotbar hotbar)
			: base(null)
		{
			SlotID = id;
			Hotbar = hotbar;
			ClickAnimColour.OnColour = new ColourF(0.75f, 0.75f, 0.75f, 1f);
		}

		public void SetItem(PlayerItem item, bool highlight)
		{
			ClearChildren();
			ToolTipText = null;
			if (item != null)
			{
				PlayerItemIcon child = new PlayerItemIcon(item, Hotbar.TileSize);
				Add(child);
				ToolTipText = item.Name;
			}
			SetHighlight(highlight);
		}

		public void SetHighlight(bool highlight)
		{
			if (highlight)
			{
				if (Highlight == null)
				{
					float tileSize = Hotbar.TileSize;
					float tileSpacing = Hotbar.TileSpacing;
					ColourF slotHighlightColour = Hotbar.SlotHighlightColour;
					float num = tileSize + tileSpacing * 2f;
					float num2 = tileSpacing + tileSize;
					Highlight = new UIControl();
					Highlight.SetDesignSize(num, num);
					Highlight.SetDesignPosition(0f - tileSpacing, 0f - tileSpacing);
					UIControl uIControl = new UIControl
					{
						DrawBacking = true,
						BackColour = slotHighlightColour
					};
					uIControl.SetDesignSize(num, tileSpacing);
					uIControl.SetDesignPosition(0f, 0f);
					Highlight.Add(uIControl);
					UIControl uIControl2 = new UIControl
					{
						DrawBacking = true,
						BackColour = slotHighlightColour
					};
					uIControl2.SetDesignSize(num, tileSpacing);
					uIControl2.SetDesignPosition(0f, num2);
					Highlight.Add(uIControl2);
					UIControl uIControl3 = new UIControl
					{
						DrawBacking = true,
						BackColour = slotHighlightColour
					};
					uIControl3.SetDesignSize(tileSpacing, tileSize);
					uIControl3.SetDesignPosition(0f, tileSpacing);
					Highlight.Add(uIControl3);
					UIControl uIControl4 = new UIControl
					{
						DrawBacking = true,
						BackColour = slotHighlightColour
					};
					uIControl4.SetDesignSize(tileSpacing, tileSize);
					uIControl4.SetDesignPosition(num2, tileSpacing);
					Highlight.Add(uIControl4);
					Add(Highlight);
				}
				else
				{
					if (Highlight.Parent == null)
					{
						Add(Highlight);
					}
					Highlight.Visible = true;
				}
			}
			else if (Highlight != null)
			{
				Highlight.Visible = false;
			}
		}
	}

	public Player Player;

	public PlayerUI PlayerUI;

	public float TileSpacing;

	public float TileSize;

	public int SlotCount;

	public int RowCount;

	public int CurrentPage;

	public int CurrentLoadout;

	public string CurrentLoadoutName = "Default";

	public Dictionary<string, int> LoadoutIDs = new Dictionary<string, int>();

	public Dictionary<int, SlotButton> Slots = new Dictionary<int, SlotButton>();

	public Dictionary<int, PlayerItem> Items = new Dictionary<int, PlayerItem>();

	public UIText[] Numbers;

	public UIAutoHideAnim Anim;

	public SlotButton DragSource;

	public PlayerTool CurrentTool;

	public bool KeepVisibleOnSlotPress = true;

	public bool KeepVisibleWhenDragging = true;

	public bool KeepVisibleWhenMenuOpen;

	public bool KeepVisibleOnLoadoutSwap;

	public bool KeepVisibleWhenMouseVisible;

	public bool KeepVisibleWhenMouseNearby = true;

	public bool KeepVisibleAllowInEditorMode = true;

	public float MouseCursorNearbyDist = 30f;

	public ColourF SlotHighlightColour;

	public static Setting BarColourSetting = Settings.Register("PlayerUI.HotbarColour", SettingType.Vector4, new Vector4(1f, 1f, 1f, 0.75f));

	public static Setting SelColourSetting = Settings.Register("PlayerUI.HotbarColourHighlight", SettingType.Vector4, new Vector4(0f, 0.45f, 1f, 0.5f));

	public static Setting SlotCountSetting = Settings.Register("PlayerUI.HotbarSlotCount", SettingType.Int, 12);

	public static Setting RowCountSetting = Settings.Register("PlayerUI.HotbarRowCount", SettingType.Int, 1);

	public static Setting TileSizeSetting = Settings.Register("PlayerUI.HotbarTileSize", SettingType.Int, 32, requireRestart: true);

	public static Setting TileSpacingSetting = Settings.Register("PlayerUI.HotbarTileSpacing", SettingType.Int, 2, requireRestart: true);

	public PlayerHotbar(PlayerUI ui)
	{
		Player = ui.Player;
		PlayerUI = ui;
		SortOrder = 1000000;
		Visible = false;
		NeedsUpdate = true;
		DrawBacking = true;
		Anchor = UIAnchor.Bottom;
		LoadoutIDs["Default"] = 0;
		DoLayout();
		Anim = new UIAutoHideAnim(this);
		SetAnims(Anim);
		ui.KeepCachedControls.Add(this);
	}

	public void DoLayout()
	{
		TileSize = TileSizeSetting.GetInt();
		TileSpacing = TileSpacingSetting.GetInt();
		SlotHighlightColour = new ColourF(SelColourSetting.GetVector4());
		BackColour = new ColourF(BarColourSetting.GetVector4());
		SlotCount = SlotCountSetting.GetInt();
		RowCount = RowCountSetting.GetInt();
		ClearChildren();
		float num = TileSize + TileSpacing;
		float num2 = (float)SlotCount * num + TileSpacing;
		float num3 = (float)RowCount * num + TileSpacing;
		SetDesignSize(num2, num3);
		SetDesignPosition((1920f - num2) * 0.5f, 1080f - num3);
		Parent?.AnchorChild(this);
		int num4 = CurrentLoadout * 1000000 + CurrentPage * 10000;
		for (int i = 0; i < RowCount; i++)
		{
			for (int j = 0; j < SlotCount; j++)
			{
				int num5 = num4 + i * 100 + j;
				if (!Slots.TryGetValue(num5, out var value))
				{
					Items.TryGetValue(num5, out var value2);
					value = new SlotButton(num5, this);
					value.SetDesignSize(TileSize, TileSize);
					value.SetItem(value2, value2 != null && value2 == CurrentTool);
					value.OnDragBegin += Slot_OnDragBegin;
					value.OnDragContinue += Slot_OnDragContinue;
					value.OnDragEnd += Slot_OnDragEnd;
					value.OnClick += Slot_OnClick;
					Slots[num5] = value;
				}
				float x = (float)j * num + TileSpacing;
				float y = num3 - (float)(i + 1) * num;
				value.SetDesignPosition(x, y);
				Add(value);
			}
		}
		if (Numbers == null || Numbers.Length != SlotCount)
		{
			Numbers = new UIText[SlotCount];
			string text = "1234567890-=";
			int num6 = Math.Min(SlotCount, text.Length);
			for (int k = 0; k < num6; k++)
			{
				string text2 = text[k].ToString();
				Numbers[k] = new UIText(text2, autosize: true)
				{
					ForeColour = new ColourF(1f, 1f, 1f, 0.8f),
					TextShadow = true,
					TextShadowOffset = Vector2.Zero,
					TextShadowColour = new ColourF(0f, 0f, 0f, 0.8f)
				};
			}
		}
		for (int l = 0; l < SlotCount; l++)
		{
			float x2 = (float)l * num + 3f;
			float y2 = (float)(RowCount - 1) * num - 1f;
			UIText uIText = Numbers[l];
			if (uIText != null)
			{
				uIText.SetDesignPosition(x2, y2);
				Add(uIText);
				continue;
			}
			break;
		}
	}

	public void ProcessInputs(InputManager input)
	{
		bool shiftPressed = input.ShiftPressed;
		bool ctrlPressed = input.CtrlPressed;
		if (input.IsButtonJustPressed("Slot1"))
		{
			InputSlotPress(0, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot2"))
		{
			InputSlotPress(1, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot3"))
		{
			InputSlotPress(2, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot4"))
		{
			InputSlotPress(3, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot5"))
		{
			InputSlotPress(4, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot6"))
		{
			InputSlotPress(5, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot7"))
		{
			InputSlotPress(6, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot8"))
		{
			InputSlotPress(7, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot9"))
		{
			InputSlotPress(8, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot10"))
		{
			InputSlotPress(9, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot11"))
		{
			InputSlotPress(10, shiftPressed, ctrlPressed);
		}
		if (input.IsButtonJustPressed("Slot12"))
		{
			InputSlotPress(11, shiftPressed, ctrlPressed);
		}
		Vector2 clientMousePosition = GetClientMousePosition();
		Vector2 vector = clientMousePosition - new Vector2(MouseCursorNearbyDist);
		Vector2 vector2 = clientMousePosition + new Vector2(MouseCursorNearbyDist);
		bool flag = vector2.X >= 0f && vector.X <= Size.X && vector2.Y >= 0f && vector.Y <= Size.Y;
		bool mouseCursorVisible = input.MouseCursorVisible;
		if (Anim != null)
		{
			bool flag2 = KeepVisibleAllowInEditorMode || Player.Mode == PlayerMode.Character;
			if (KeepVisibleWhenMouseVisible & mouseCursorVisible & flag2)
			{
				Anim.KeepVisibleFlag = true;
			}
			if (KeepVisibleWhenMouseNearby & flag & mouseCursorVisible & flag2)
			{
				Anim.KeepVisibleFlag = true;
			}
			if (KeepVisibleWhenMenuOpen && PlayerUI.MenuVisible)
			{
				Anim.KeepVisibleFlag = true;
			}
			if (KeepVisibleWhenDragging && PlayerUI.DragItem != null)
			{
				Anim.KeepVisibleFlag = true;
			}
		}
	}

	private void InputSlotPress(int slot, bool row2, bool pageswap)
	{
		if (pageswap)
		{
			SetCurrentPage(slot);
		}
		else
		{
			ActivateSlot(slot + (row2 ? 100 : 0));
		}
		if (KeepVisibleOnSlotPress && Anim != null)
		{
			Anim.KeepVisibleFlag = true;
		}
	}

	private void ActivateSlot(int slot)
	{
		int key = CurrentLoadout * 1000000 + CurrentPage * 10000 + slot;
		Slots.TryGetValue(key, out var value);
		if (value != null)
		{
			value.ClickAnimColour.Value = 1f;
			value.Focus();
			Items.TryGetValue(key, out var value2);
			Player?.ActivateItem(value2);
		}
	}

	private int GetLoadoutID(string loadout)
	{
		if (!LoadoutIDs.TryGetValue(loadout, out var value))
		{
			value = LoadoutIDs.Count;
			LoadoutIDs[loadout] = value;
		}
		return value;
	}

	public void SetCurrentLoadout(string loadout)
	{
		CurrentLoadoutName = loadout;
		CurrentLoadout = GetLoadoutID(loadout);
		DoLayout();
		if (KeepVisibleOnLoadoutSwap && Anim != null)
		{
			Anim.KeepVisibleFlag = true;
		}
	}

	public void SetCurrentPage(int page)
	{
		CurrentPage = page;
		DoLayout();
	}

	public void SetCurrentTool(PlayerTool tool)
	{
		if (CurrentTool == tool)
		{
			return;
		}
		CurrentTool = tool;
		foreach (KeyValuePair<int, PlayerItem> item in Items)
		{
			Slots.TryGetValue(item.Key, out var value);
			value?.SetHighlight(item.Value != null && item.Value == tool);
		}
	}

	public void TryDropItem(PlayerItem item)
	{
		if (DragSource != null)
		{
			int slotID = DragSource.SlotID;
			int hoveredSlotID = GetHoveredSlotID();
			if (slotID != hoveredSlotID)
			{
				Items.TryGetValue(slotID, out var value);
				Items.TryGetValue(hoveredSlotID, out var value2);
				SetSlotItem(hoveredSlotID, value);
				SetSlotItem(slotID, value2);
				DragSource.SetFocusedBubble(focused: false);
			}
		}
		else
		{
			int hoveredSlotID2 = GetHoveredSlotID();
			if (hoveredSlotID2 >= 0)
			{
				SetSlotItem(hoveredSlotID2, item);
			}
		}
	}

	public void SetSlotItem(string loadout, int slotid, PlayerItem item)
	{
		if (!string.IsNullOrEmpty(loadout) && slotid >= 0)
		{
			int loadoutID = GetLoadoutID(loadout);
			slotid += loadoutID * 1000000;
			SetSlotItem(slotid, item);
		}
	}

	private void SetSlotItem(int slotid, PlayerItem item)
	{
		if (slotid >= 0)
		{
			if (item != null)
			{
				Items[slotid] = item;
			}
			else
			{
				Items.Remove(slotid);
			}
			Slots.TryGetValue(slotid, out var value);
			value?.SetItem(item, item != null && item == CurrentTool);
		}
	}

	private void Slot_OnDragBegin(UIControl control)
	{
		DragSource = control as SlotButton;
		int slotID = DragSource.SlotID;
		if (slotID >= 0)
		{
			Items.TryGetValue(slotID, out var value);
			if (value != null)
			{
				PlayerUI.DragItemBegin(value);
			}
		}
	}

	private void Slot_OnDragContinue(UIControl control)
	{
		PlayerUI.DragItemContinue(DragSource);
	}

	private void Slot_OnDragEnd(UIControl control)
	{
		PlayerUI.DragItemEnd();
		DragSource = null;
	}

	private void Slot_OnClick(UIControl control, int button)
	{
		if (PlayerUI.DragIcon == null && control is SlotButton { SlotID: var slotID })
		{
			Items.TryGetValue(slotID, out var value);
			if (value != null)
			{
				Player?.ActivateItem(value);
			}
		}
	}

	private int GetHoveredSlotID()
	{
		Vector2 clientMousePosition = GetClientMousePosition();
		float num = TileSize + TileSpacing;
		Vector2 vector = (clientMousePosition / num).Floor();
		int num2 = (int)vector.X;
		int num3 = RowCount - 1 - (int)vector.Y;
		if (num2 < 0)
		{
			return -1;
		}
		if (num3 < 0)
		{
			return -1;
		}
		if (num2 >= SlotCount)
		{
			return -1;
		}
		if (num3 >= RowCount)
		{
			return -1;
		}
		Vector2 vector2 = vector * num;
		Vector2 vector3 = clientMousePosition - vector2;
		if (vector3.X <= TileSpacing)
		{
			return -1;
		}
		if (vector3.Y <= TileSpacing)
		{
			return -1;
		}
		return CurrentLoadout * 1000000 + CurrentPage * 10000 + num3 * 100 + num2;
	}
}
