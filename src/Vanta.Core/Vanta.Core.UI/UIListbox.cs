using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIListbox : UIScrollbox
{
	public Vector2 ItemSize = new Vector2(40f, 20f);

	public Vector2 ItemSpacing = new Vector2(0f, 0f);

	public Vector2 ListPadding = new Vector2(0f, 0f);

	public bool SelectNextWrapping;

	public UIListboxItem HoveredItem;

	public UIListboxItem SelectedItem;

	public UIHoverAnimColour HoverAnimColour;

	public UIFocusAnimColour FocusAnimColour;

	public static ColourF SelectionColour = new ColourF(UITextEdit.SelectionColourSetting.GetVector4());

	public static ColourF HoverColour = new ColourF(0.5f);

	public object SelectedValue => SelectedItem?.Value;

	public event UIControlEventHandler OnItemSelected;

	public event UIControlEventHandler OnSelectedItemChanged;

	public UIListbox(bool vertical = true, bool animate = true)
		: base(vertical, !vertical)
	{
		ContentAutoResize = false;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.5f);
		CaptureKeyStrokes = true;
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

	public UIListboxItem AddItem(object obj, bool dolayout = true)
	{
		UIListboxItem uIListboxItem = obj as UIListboxItem;
		if (uIListboxItem == null)
		{
			uIListboxItem = new UIListboxItem(obj);
		}
		AddContent(uIListboxItem);
		if (dolayout)
		{
			LayoutItems();
		}
		return uIListboxItem;
	}

	public void AddItems(IEnumerable<object> items)
	{
		if (items == null)
		{
			return;
		}
		foreach (object item in items)
		{
			UIListboxItem uIListboxItem = item as UIListboxItem;
			if (uIListboxItem == null)
			{
				uIListboxItem = new UIListboxItem(item);
			}
			AddContent(uIListboxItem);
		}
		LayoutItems();
	}

	public void RemoveItem(UIListboxItem item)
	{
		RemoveContent(item);
		LayoutItems();
	}

	public void ClearItems()
	{
		SelectedItem = null;
		ClearContent();
		LayoutItems();
	}

	public void LayoutItems()
	{
		List<UIControl> children = ContentArea.Children;
		if (children == null)
		{
			ContentArea.SetDesignSize(0f, 0f);
			UpdateScrollBars();
			return;
		}
		Vector2 vector = ListPadding * 2f;
		int count = children.Count;
		Vector2 vector2 = (ScrollHorizontal ? new Vector2(vector.X, 0f) : new Vector2(0f, vector.Y));
		Vector2 vector3 = count * ItemSize + (count - 1) * ItemSpacing + vector2;
		float x = (ScrollHorizontal ? vector3.X : Size.X);
		float y = (ScrollHorizontal ? Size.Y : vector3.Y);
		ContentArea.SetDesignSize(x, y);
		Vector3 designPosition = new Vector3(ListPadding, 0f);
		Vector2 vector4 = Size.XY() - vector;
		for (int i = 0; i < children.Count; i++)
		{
			UIControl uIControl = children[i];
			uIControl.SetDesignPosition(designPosition);
			if (ScrollHorizontal)
			{
				uIControl.SetSize(new Vector3(ItemSize.X, vector4.Y, 0f));
				designPosition.X += ItemSize.X + ItemSpacing.X;
			}
			else
			{
				uIControl.SetSize(new Vector3(vector4.X, ItemSize.Y, 0f));
				designPosition.Y += ItemSize.Y + ItemSpacing.Y;
			}
		}
		UpdateScrollBars();
	}

	public override void AnchorChildren()
	{
		LayoutItems();
		UpdateContentPosition();
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (!Visible)
		{
			return;
		}
		UIListboxItem item = (Hovered ? GetHoveredItem() : null);
		HoverItem(item);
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
		int val = Math.Max(0, count - 1);
		Vector2 value = ItemSize + ItemSpacing;
		Vector2 vector = Vector2.Max(Vector2.One, value);
		Vector3 vector2 = new Vector3(-ListPadding, 0f) - ContentArea.Position;
		Vector3 v = vector2 + Size;
		Vector2 vector3 = vector2.XY() / vector;
		Vector2 vector4 = v.XY() / vector;
		int num = Math.Min(Math.Max(0, (int)(ScrollHorizontal ? vector3.X : vector3.Y)), val);
		int num2 = Math.Min(Math.Max(0, (int)(ScrollHorizontal ? vector4.X : vector4.Y)), val);
		for (int i = 0; i < num; i++)
		{
			children[i].Visible = false;
		}
		for (int j = num; j <= num2; j++)
		{
			if (children[j] is UIListboxItem uIListboxItem)
			{
				UpdateItemBackColour(uIListboxItem);
				uIListboxItem.Visible = true;
			}
		}
		for (int k = num2 + 1; k < count; k++)
		{
			children[k].Visible = false;
		}
	}

	private void UpdateItemBackColour(UIItem i)
	{
		ColourF backColour;
		if (i.Selected)
		{
			backColour = SelectionColour;
		}
		else
		{
			backColour = (i.ItemHovered ? HoverColour : new ColourF(0));
		}
		i.DrawBacking = i.Selected || i.ItemHovered;
		i.BackColour = backColour;
	}

	public override void MouseDown(int button, int clicks)
	{
		if (button == 0)
		{
			UIListboxItem hoveredItem = GetHoveredItem();
			SelectItem(hoveredItem);
		}
		base.MouseDown(button, clicks);
	}

	public void SelectItemByValue(object val, bool raiseevent = true)
	{
		UIListboxItem item = FindItem(val);
		SelectItem(item, raiseevent);
	}

	public void SelectItem(UIListboxItem item, bool raiseevent = true)
	{
		if (SelectedItem == item)
		{
			if (raiseevent && OnItemSelected != null)
			{
				OnItemSelected(this);
			}
			return;
		}
		if (SelectedItem != null)
		{
			SelectedItem.Selected = false;
		}
		if (item != null)
		{
			item.Selected = true;
		}
		SelectedItem = item;
		if (raiseevent)
		{
			if (OnItemSelected != null)
			{
				OnItemSelected(this);
			}
			if (OnSelectedItemChanged != null)
			{
				OnSelectedItemChanged(this);
			}
		}
	}

	public void HoverItem(UIListboxItem item)
	{
		if (HoveredItem != item)
		{
			if (HoveredItem != null)
			{
				HoveredItem.ItemHovered = false;
			}
			if (item != null)
			{
				item.ItemHovered = true;
			}
			HoveredItem = item;
		}
	}

	public UIListboxItem GetHoveredItem()
	{
		List<UIControl> children = ContentArea.Children;
		if (children == null)
		{
			return null;
		}
		Vector2 vector = ContentArea.GetClientMousePosition() - ListPadding;
		Vector2 vector2 = ItemSize + ItemSpacing;
		int num = (int)(ScrollHorizontal ? (vector.X / vector2.X) : (vector.Y / vector2.Y));
		if (num < 0)
		{
			return null;
		}
		if (num >= children.Count)
		{
			return null;
		}
		return children[num] as UIListboxItem;
	}

	public UIListboxItem FindItem(object val)
	{
		List<UIControl> children = ContentArea.Children;
		if (children == null)
		{
			return null;
		}
		if (val is string text)
		{
			foreach (UIControl item in children)
			{
				if (item is UIListboxItem uIListboxItem && uIListboxItem.Value as string == text)
				{
					return uIListboxItem;
				}
			}
		}
		else
		{
			foreach (UIControl item2 in children)
			{
				if (item2 is UIListboxItem uIListboxItem2 && uIListboxItem2.Value == val)
				{
					return uIListboxItem2;
				}
			}
		}
		return null;
	}

	public UIListboxItem FindItem(string text, int startIndex = 0)
	{
		List<UIControl> children = ContentArea.Children;
		if (children == null)
		{
			return null;
		}
		while (true)
		{
			UIListboxItem uIListboxItem = null;
			for (int i = startIndex; i < children.Count; i++)
			{
				if (!(children[i] is UIListboxItem { Text: var text2 } uIListboxItem2) || text2?.Text == null || !uIListboxItem2.Text.Text.StartsWith(text, StringComparison.InvariantCultureIgnoreCase))
				{
					continue;
				}
				if (uIListboxItem != null)
				{
					if (uIListboxItem2.Text.Text.Length < uIListboxItem.Text.Text.Length)
					{
						uIListboxItem = uIListboxItem2;
					}
				}
				else
				{
					uIListboxItem = uIListboxItem2;
				}
			}
			if (uIListboxItem != null)
			{
				return uIListboxItem;
			}
			if (startIndex == 0)
			{
				break;
			}
			startIndex = 0;
		}
		return null;
	}

	public int GetSelectedIndex()
	{
		return ContentArea.Children?.IndexOf(SelectedItem) ?? (-1);
	}

	public void SelectNextItem(int dir)
	{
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
		int i = GetSelectedIndex() + dir;
		if (SelectNextWrapping)
		{
			for (; i < 0; i += count)
			{
			}
			while (i >= count)
			{
				i -= count;
			}
		}
		else
		{
			i = Math.Min(Math.Max(0, i), count - 1);
		}
		UIListboxItem uIListboxItem = children[i] as UIListboxItem;
		SelectItem(uIListboxItem);
		ScrollIntoView(uIListboxItem);
	}

	public override void KeyStroke(in InputKeyStroke key)
	{
		base.KeyStroke(in key);
		if (key.Pressed)
		{
			switch (key.Key)
			{
			case InputKeys.Up:
				SelectNextItem(-1);
				return;
			case InputKeys.Down:
				SelectNextItem(1);
				return;
			}
		}
		char c = key.Char;
		if (!char.IsControl(c))
		{
			string text = c.ToString();
			int startIndex = Math.Max(GetSelectedIndex() + 1, 0);
			UIListboxItem uIListboxItem = FindItem(text, startIndex);
			if (uIListboxItem != null)
			{
				SelectItem(uIListboxItem);
				ScrollIntoView(SelectedItem);
			}
		}
	}
}
