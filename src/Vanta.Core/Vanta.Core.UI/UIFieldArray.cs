using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldArray : UIField
{
	public bool ArrayEditable = true;

	public int ItemCount;

	public int ItemHeight = 20;

	public int ItemSpacing = 5;

	public int ItemRightPad = 50;

	public UIButton ItemAddButton;

	public UIButton ItemRemoveButton;

	public UIButton ItemReorderButton;

	public UIControl ItemHoverControl;

	public Func<int, UIControl> ItemCreateFunc;

	public List<UIControl> ItemControls = new List<UIControl>();

	public Action<int, UIControl> OnItemEdited;

	public Action<int> OnItemAdded;

	public Action<int> OnItemRemoved;

	public Action<int, int> OnItemReordered;

	public Action OnArrayChanged;

	private bool ItemDragging;

	private int ItemDragIndex;

	public int ItemWidth => OuterWidth - ItemRightPad;

	public UIFieldArray()
	{
		NeedsRenderSync = true;
		ItemAddButton = new UIButton(UIIcons.AddButton.Default, UITextureMode.DistanceField);
		ItemAddButton.ToolTipText = "Add item";
		ItemAddButton.OnClick += ItemAddButton_OnClick;
		Add(ItemAddButton);
		ItemRemoveButton = new UIButton(UIIcons.DeleteButton.Default, UITextureMode.DistanceField);
		ItemRemoveButton.ToolTipText = "Delete";
		ItemRemoveButton.OnClick += ItemRemoveButton_OnClick;
		ItemReorderButton = new UIButton(UIIcons.GripButton.Default, UITextureMode.DistanceField);
		ItemReorderButton.MouseCursor = InputMouseCursor.SizeNS;
		ItemReorderButton.ClickAnimOffset.OnOffset = Vector3.Zero;
		ItemReorderButton.OnMouseDown += ItemReorderButton_OnMouseDown;
		ItemReorderButton.OnMouseUp += ItemReorderButton_OnMouseUp;
		ItemHoverControl = new UIControl();
		ItemHoverControl.SetDesignSize(OuterWidth, ItemHeight);
		ItemHoverControl.Visible = false;
		ItemHoverControl.DrawBacking = true;
		ItemHoverControl.BackColour = new ColourF(0.25f, 0.25f, 0.25f, 1f);
		ItemHoverControl.Add(ItemRemoveButton);
		ItemHoverControl.Add(ItemReorderButton);
		Add(ItemHoverControl);
	}

	public void ClearItems()
	{
		SetItemCount(0);
	}

	public void AddItem()
	{
		int itemCount = ItemCount;
		SetItemCount(itemCount + 1);
		if (OnItemAdded != null)
		{
			OnItemAdded(itemCount);
		}
		if (OnArrayChanged != null)
		{
			OnArrayChanged();
		}
	}

	public void RemoveItem(int index)
	{
		if (index >= 0 && index < ItemCount)
		{
			ItemControls.RemoveAt(index);
			SetItemCount(ItemCount - 1);
			if (OnItemRemoved != null)
			{
				OnItemRemoved(index);
			}
			if (OnArrayChanged != null)
			{
				OnArrayChanged();
			}
		}
	}

	public void ReorderItem(int indexFrom, int indexTo)
	{
		if (indexTo < 0 || indexFrom < 0)
		{
			return;
		}
		int count = ItemControls.Count;
		if (indexTo >= count || indexFrom >= count)
		{
			return;
		}
		if (indexFrom == indexTo)
		{
			LayoutItems();
			return;
		}
		UIControl[] array = new UIControl[count];
		array[indexTo] = ItemControls[indexFrom];
		for (int i = 0; i < count; i++)
		{
			if (i != indexFrom)
			{
				int num;
				if (i >= indexFrom)
				{
					num = ((i > indexTo) ? i : (i - 1));
				}
				else
				{
					num = ((i >= indexTo) ? (i + 1) : i);
				}
				array[num] = ItemControls[i];
			}
		}
		ItemControls.Clear();
		ItemControls.AddRange(array);
		LayoutItems();
		if (OnItemReordered != null)
		{
			OnItemReordered(indexFrom, indexTo);
		}
		if (OnArrayChanged != null)
		{
			OnArrayChanged();
		}
	}

	public void SetItemCount(int count)
	{
		ItemCount = count;
		if (count > 0)
		{
			UIControl[] array = new UIControl[count];
			for (int i = 0; i < count; i++)
			{
				UIControl uIControl = ((i < ItemControls.Count) ? ItemControls[i] : null);
				if (uIControl == null && ItemCreateFunc != null)
				{
					uIControl = ItemCreateFunc(i);
				}
				if (uIControl == null)
				{
					uIControl = new UIFieldArrayText($"Item {i}");
				}
				array[i] = uIControl;
			}
			ItemControls.Clear();
			ItemControls.AddRange(array);
		}
		else
		{
			ItemControls.Clear();
		}
		LayoutItems();
		ClearChildren();
		Add(ItemHoverControl);
		Add(ItemControls);
		Add(ItemAddButton);
	}

	public void SetArrayEditable(bool editable)
	{
		ArrayEditable = editable;
		ItemAddButton.Visible = editable;
		ItemHoverControl.Visible = editable;
	}

	public void LayoutItems()
	{
		OuterWidth = (int)Size.X;
		int itemWidth = ItemWidth;
		int num = ItemHeight + ItemSpacing;
		for (int i = 0; i < ItemControls.Count; i++)
		{
			UIControl uIControl = ItemControls[i];
			if (uIControl != null)
			{
				uIControl.SetDesignPosition(0f, i * num);
				uIControl.SetSize(new Vector3(itemWidth, ItemHeight, 0f));
			}
		}
		ItemAddButton?.SetDesignPosition(10f, ItemCount * num + 3);
		int num2 = (ItemHeight + ItemSpacing) * ItemCount + (ArrayEditable ? ItemHeight : 0);
		Size = new Vector3(Size.X, num2, Size.Z);
		if (Parent is UIFlowbox uIFlowbox)
		{
			uIFlowbox.DoFlowLayout();
		}
		if (Parent?.Parent is UIScrollbox uIScrollbox)
		{
			uIScrollbox.ResizeForChildren();
		}
	}

	public override void AnchorChildren()
	{
		LayoutItems();
	}

	public override void AnchorChild(UIControl c)
	{
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		Vector2 clientMousePosition = GetClientMousePosition();
		bool hovered = Hovered;
		int num = ItemHeight + ItemSpacing;
		int num2 = (ItemDragging ? ItemDragIndex : ((int)(clientMousePosition.Y / (float)num)));
		int num3 = num2 * num;
		bool flag = num2 >= 0 && num2 < ItemCount;
		int num4 = ItemWidth + 5;
		bool flag2 = (ArrayEditable & flag) && (hovered || ItemDragging);
		if (flag2)
		{
			ItemHoverControl.SetDesignSize(Size.X, ItemHeight);
			ItemHoverControl.SetDesignPosition(0f, num3);
			ItemRemoveButton.SetDesignPosition(num4 + 25, 3f);
			ItemReorderButton.SetDesignPosition(num4, 3f);
		}
		ItemHoverControl.Visible = flag2;
		if (!ItemDragging)
		{
			return;
		}
		int num5 = ItemCount - 1;
		int num6 = Math.Min(Math.Max(0, (int)(clientMousePosition.Y / (float)num)), num5);
		int itemDragIndex = ItemDragIndex;
		float y = Math.Min(Math.Max(0f, (float)num3 + Canvas.MouseDragDelta.Y), num5 * num);
		UIControl itemControl = GetItemControl(itemDragIndex);
		if (itemControl != null)
		{
			itemControl.SetDesignPosition(0f, y);
			ItemHoverControl.SetDesignPosition(0f, y);
		}
		for (int i = 0; i < ItemControls.Count; i++)
		{
			if (i != itemDragIndex)
			{
				UIControl uIControl = ItemControls[i];
				if (uIControl != null)
				{
					int num7 = ((i >= itemDragIndex) ? ((i > num6) ? i : (i - 1)) : ((i >= num6) ? (i + 1) : i)) * num;
					float y2 = FloatUtil.Lerp(uIControl.Position.Y, num7, 0.51f);
					uIControl.SetDesignPosition(0f, y2);
				}
			}
		}
	}

	private int GetItemIndex(UIControl item)
	{
		for (int i = 0; i < ItemControls.Count; i++)
		{
			if (ItemControls[i] == item)
			{
				return i;
			}
		}
		return -1;
	}

	private int GetHoveredIndex()
	{
		Vector2 clientMousePosition = GetClientMousePosition();
		int num = ItemHeight + ItemSpacing;
		int num2 = (int)(clientMousePosition.Y / (float)num);
		if (num2 < 0)
		{
			return -1;
		}
		if (num2 >= ItemCount)
		{
			return -1;
		}
		return num2;
	}

	private UIControl GetItemControl(int idx)
	{
		if (idx < 0)
		{
			return null;
		}
		if (idx >= ItemControls.Count)
		{
			return null;
		}
		return ItemControls[idx];
	}

	private void ItemAddButton_OnClick(UIControl control, int button)
	{
		AddItem();
	}

	private void ItemRemoveButton_OnClick(UIControl control, int button)
	{
		RemoveItem(GetHoveredIndex());
	}

	private void ItemReorderButton_OnMouseDown(UIControl control, int button, int clicks)
	{
		ItemDragIndex = GetHoveredIndex();
		ItemDragging = true;
		ItemHoverControl.BringToFront();
		GetItemControl(ItemDragIndex)?.BringToFront();
	}

	private void ItemReorderButton_OnMouseUp(UIControl control, int button, int clicks)
	{
		ItemDragging = false;
		ItemHoverControl.SendToBack();
		Vector2 clientMousePosition = GetClientMousePosition();
		int num = ItemHeight + ItemSpacing;
		int val = ItemCount - 1;
		int indexTo = Math.Min(Math.Max(0, (int)(clientMousePosition.Y / (float)num)), val);
		ReorderItem(ItemDragIndex, indexTo);
	}

	public void ItemEdited(UIControl item)
	{
		if (OnItemEdited != null)
		{
			OnItemEdited(GetItemIndex(item), item);
		}
		if (OnArrayChanged != null)
		{
			OnArrayChanged();
		}
	}
}
