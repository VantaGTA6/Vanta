using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class SideMenuDropdown : SideMenuButton
{
	public UIControl Arrow;

	public UIControl Popup;

	public UIScrollbox PopupScrollbox;

	public UITextEdit PopupTextbox;

	public UIListbox PopupListbox;

	public Vector2 PopupPadding = new Vector2(10f);

	public UIPopupShowHideAnim PopupAnim;

	public List<object> Items = new List<object>();

	public List<UIListboxItem> ListboxItems = new List<UIListboxItem>();

	public List<UIListboxItem> FilteredItems = new List<UIListboxItem>();

	public string FieldNameText;

	public bool IsList;

	public bool TextTyped;

	public object SelectedItem;

	public string SelectedText => SelectedItem?.ToString() ?? "";

	public string SelectedFieldText
	{
		get
		{
			if (!string.IsNullOrEmpty(FieldNameText))
			{
				return FieldNameText + ": " + SelectedText;
			}
			return SelectedText;
		}
	}

	public event UIControlEventHandler OnSelectedItemChanged;

	public SideMenuDropdown(float voffset, bool isList = true)
		: base("", voffset, null)
	{
		IsList = isList;
		TextRightPadding = new Vector2(16f, 0f);
		CaptureKeyStrokes = true;
		CanScroll = true;
		Arrow = new UIControl();
		Arrow.Texture = UIIcons.DropdownArrow.Down;
		Arrow.TextureMode = UITextureMode.DistanceField;
		Arrow.DrawBacking = true;
		Arrow.BackColour = new ColourF(0f, 0f, 0f, 1f);
		Arrow.SetDesignSize(14f, 14f);
		Arrow.SetDesignPosition(183f, 7f);
		Add(Arrow);
		Popup = new UIControl();
		Popup.SortOrder = 1000000000;
		Popup.ClipChildren = true;
		Popup.DrawBacking = true;
		Popup.CanFocus = true;
		Popup.BackColour = new ColourF(0.1f, 0.1f, 0.1f, 1f);
		Popup.GradColourX = new ColourF(0.1f, 0.1f, 0.1f, 0f);
		Popup.GradColourY = new ColourF(0f, 0f, 0f, -0.3f);
		Popup.SetDesignSize(220f, 30f);
		if (IsList)
		{
			PopupTextbox = new UITextEdit();
			PopupTextbox.SetDesignSize(200f, 20f);
			PopupTextbox.SetDesignPosition(PopupPadding.X, PopupPadding.Y);
			PopupTextbox.OnClick += PopupTextbox_OnClick;
			PopupTextbox.OnTextChanged += PopupTextbox_OnTextChanged;
			Popup.Add(PopupTextbox);
			PopupListbox = new UIListbox(vertical: true, animate: false);
			PopupListbox.BackColour = new ColourF(0f, 0f, 0f, 0.6f);
			PopupListbox.SetScrollIncrements(60f);
			PopupListbox.SetDesignSize(200f, 30f);
			PopupListbox.OnItemSelected += PopupListbox_OnItemSelected;
			Popup.Add(PopupListbox);
		}
		else
		{
			PopupScrollbox = new UIScrollbox();
			Popup.Add(PopupScrollbox);
		}
		PopupAnim = new UIPopupShowHideAnim(this, Popup);
		AddAnims(PopupAnim);
	}

	public void AddPopupControl(UIControl c)
	{
		PopupScrollbox?.AddContent(c, resizeContent: true);
	}

	public void ClearItems(bool raiseEvent = true)
	{
		SelectItem(null, raiseEvent);
		Items.Clear();
		BuildPopup();
	}

	public void AddItem(object obj, bool select = false)
	{
		Items.Add(obj);
		BuildPopup();
		if (select)
		{
			SelectItem(obj);
		}
	}

	public void AddItems(params object[] items)
	{
		if (items != null && items.Length != 0 && (items.Length != 1 || items[0] != null))
		{
			Items.AddRange(items);
			BuildPopup();
		}
	}

	public void SelectItem(object obj, bool raiseEvent = true)
	{
		bool flag = SelectedItem != obj;
		SelectedItem = obj;
		SetText(SelectedFieldText);
		if (!TextTyped)
		{
			PopupTextbox?.SetText(SelectedText, setsel: true, canundo: false, raiseevent: false);
		}
		PopupListbox?.SelectItemByValue(SelectedItem, raiseevent: false);
		if ((raiseEvent & flag) && OnSelectedItemChanged != null)
		{
			OnSelectedItemChanged(this);
		}
	}

	private void PopupTextbox_OnClick(UIControl control, int button)
	{
		if (PopupTextbox.SelectionStart == PopupTextbox.SelectionEnd && PopupTextbox.CaretPos >= PopupTextbox.Text.Length)
		{
			PopupTextbox.SelectAll();
		}
	}

	private void PopupTextbox_OnTextChanged(UIControl control)
	{
		string text = PopupTextbox.Text;
		TextTyped = !string.IsNullOrEmpty(text);
		FilteredItems.Clear();
		foreach (UIListboxItem listboxItem in ListboxItems)
		{
			listboxItem.Selected = SelectedItem == listboxItem.Value;
			if (string.IsNullOrEmpty(text))
			{
				FilteredItems.Add(listboxItem);
				continue;
			}
			string text2 = listboxItem?.Text?.Text;
			if (!string.IsNullOrEmpty(text2) && text2.Contains(text, StringComparison.InvariantCultureIgnoreCase))
			{
				FilteredItems.Add(listboxItem);
			}
		}
		PopupListbox.ClearItems();
		PopupListbox.AddItems(FilteredItems);
		PopupListbox.SelectItemByValue(SelectedItem, raiseevent: false);
	}

	private void PopupListbox_OnItemSelected(UIControl control)
	{
		object selectedValue = PopupListbox.SelectedValue;
		if (selectedValue != null)
		{
			SelectItem(selectedValue);
			HidePopup();
		}
	}

	public void BuildPopup()
	{
		if (!IsList)
		{
			return;
		}
		ListboxItems.Clear();
		foreach (object item in Items)
		{
			UIListboxItem uIListboxItem = item as UIListboxItem;
			if (uIListboxItem == null)
			{
				uIListboxItem = new UIListboxItem(item);
			}
			ListboxItems.Add(uIListboxItem);
		}
		PopupListbox.ClearItems();
		PopupListbox.AddItems(ListboxItems);
		PopupListbox.SelectItemByValue(SelectedItem, raiseevent: false);
	}

	public void ShowPopup()
	{
		if (Popup.Parent != null)
		{
			return;
		}
		Vector3 vector = ClientToCanvas(Vector3.Zero);
		float x = vector.X - PopupPadding.X;
		Vector3 designPosition = new Vector3(x, 0f, 0f);
		float y = Canvas.Control.Size.Y;
		float x2 = Math.Max(Size.X + PopupPadding.X * 2f, 150f);
		Popup.Alpha = 0f;
		Popup.SetDesignSize(x2, y);
		Popup.SetDesignPosition(designPosition);
		PopupAnim.PopupVisible = true;
		float th = y - PopupPadding.Y * 2f;
		float tp = vector.Y + Size.Y * 0.5f;
		if (IsList)
		{
			float num = 30f;
			float num2 = Math.Min((float)Items.Count * PopupListbox.ItemSize.Y + num, th);
			float num3 = getContentPosition(num2);
			PopupTextbox.SetDesignPosition(PopupPadding.X, PopupPadding.Y + num3);
			PopupListbox.SetDesignSize(Size.X, num2 - num);
			PopupListbox.SetDesignPosition(PopupPadding.X, PopupPadding.Y + num3 + num);
			PopupListbox.ScrollIntoView(PopupListbox.SelectedItem);
			PopupListbox.SelectItemByValue(SelectedItem, raiseevent: false);
			if (string.IsNullOrEmpty(PopupTextbox.Text))
			{
				PopupTextbox.SetText(SelectedText, setsel: true, canundo: false, raiseevent: false);
			}
		}
		else
		{
			float num4 = Math.Min(PopupScrollbox.ContentArea.Size.Y, th);
			float num5 = getContentPosition(num4);
			PopupScrollbox.SetDesignPosition(PopupPadding.X, PopupPadding.Y + num5);
			PopupScrollbox.SetDesignSize(Size.X, num4);
		}
		Canvas?.Control.Add(Popup);
		Popup.Focus();
		float getContentPosition(float contentHeight)
		{
			float num6 = tp - contentHeight * 0.5f;
			if (num6 + contentHeight > th)
			{
				num6 = th - contentHeight;
			}
			if (num6 < 0f)
			{
				num6 = 0f;
			}
			return num6;
		}
	}

	public void HidePopup()
	{
		if (Canvas == null)
		{
			Popup.Canvas?.RemoveLater(Popup);
		}
		else
		{
			PopupAnim.PopupVisible = false;
		}
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (!Focused && Popup.Parent != null && !Popup.Focused)
		{
			HidePopup();
		}
	}

	public override void Click(int button)
	{
		ShowPopup();
		base.Click(button);
	}

	public override void Scroll(float value)
	{
		base.Scroll(value);
		if (!PopupAnim.PopupVisible && PopupListbox != null)
		{
			int dir = ((!(value > 0f)) ? 1 : (-1));
			PopupListbox.SelectNextItem(dir);
		}
	}

	public override void KeyStroke(in InputKeyStroke key)
	{
		base.KeyStroke(in key);
		if (key.Pressed)
		{
			if (key.Key == InputKeys.Up)
			{
				PopupListbox.SelectNextItem(-1);
			}
			if (key.Key == InputKeys.Down)
			{
				PopupListbox.SelectNextItem(1);
			}
		}
	}
}
