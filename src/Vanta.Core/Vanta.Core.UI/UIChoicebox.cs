using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIChoicebox : UIControl
{
	public UIButton LButton;

	public UIButton RButton;

	public UIButton MButton;

	public UIControl LArrow;

	public UIControl RArrow;

	public UIControl Popup;

	public UIListbox PopupListbox;

	public Vector2 PopupPadding = new Vector2(10f);

	public UIPopupShowHideAnim PopupAnim;

	public List<object> Items = new List<object>();

	public List<UIListboxItem> ListboxItems = new List<UIListboxItem>();

	public bool AllowScrollChange;

	public string FieldNameText;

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

	public UIChoicebox()
	{
		LArrow = new UIControl();
		LArrow.Texture = UIIcons.DropdownArrow.Left;
		LArrow.TextureMode = UITextureMode.DistanceField;
		LArrow.DrawBacking = true;
		LArrow.BackColour = new ColourF(0f, 0f, 0f, 1f);
		LArrow.SetDesignSize(14f, 14f);
		LArrow.SetDesignPosition(2f, 2f);
		LButton = new UIButton("");
		LButton.SetDesignSize(20f, 20f);
		LButton.SetDesignPosition(0f, 0f);
		LButton.Add(LArrow);
		LButton.ClickAnimOffset.OffsetControl = LArrow;
		LButton.OnClick += LButton_OnClick;
		Add(LButton);
		RArrow = new UIControl();
		RArrow.Texture = UIIcons.DropdownArrow.Right;
		RArrow.TextureMode = UITextureMode.DistanceField;
		RArrow.DrawBacking = true;
		RArrow.BackColour = new ColourF(0f, 0f, 0f, 1f);
		RArrow.SetDesignSize(14f, 14f);
		RArrow.SetDesignPosition(2f, 2f);
		RButton = new UIButton("");
		RButton.SetDesignSize(20f, 20f);
		RButton.SetDesignPosition(180f, 0f);
		RButton.Add(RArrow);
		RButton.ClickAnimOffset.OffsetControl = RArrow;
		RButton.OnClick += RButton_OnClick;
		Add(RButton);
		MButton = new UIButton("");
		MButton.SetDesignSize(160f, 20f);
		MButton.SetDesignPosition(20f, 0f);
		MButton.TextAlign = UITextAlign.Left;
		MButton.TextOffset = new Vector2(3f, 1f);
		MButton.ClipChildren = true;
		MButton.CanScrollWhenFocused = true;
		MButton.CaptureKeyStrokes = true;
		MButton.OnClick += MButton_OnClick;
		MButton.OnScroll += MButton_OnScroll;
		MButton.OnKeyStroke += MButton_OnKeyStroke;
		Add(MButton);
		SetDesignSize(200f, 20f);
		Popup = new UIControl();
		Popup.SortOrder = 1000000000;
		Popup.ClipChildren = true;
		Popup.DrawBacking = true;
		Popup.CanFocus = true;
		Popup.BackColour = new ColourF(0.1f, 0.1f, 0.1f, 1f);
		Popup.GradColourX = new ColourF(0.1f, 0.1f, 0.1f, 0f);
		Popup.GradColourY = new ColourF(0f, 0f, 0f, -0.3f);
		Popup.SetDesignSize(220f, 30f);
		PopupListbox = new UIListbox(vertical: true, animate: false);
		PopupListbox.BackColour = new ColourF(0f, 0f, 0f, 0.6f);
		PopupListbox.SetScrollIncrements(60f);
		PopupListbox.SetDesignSize(200f, 30f);
		PopupListbox.SelectNextWrapping = true;
		PopupListbox.OnItemSelected += PopupListbox_OnItemSelected;
		Popup.Add(PopupListbox);
		PopupAnim = new UIPopupShowHideAnim(this, Popup);
		SetAnims(PopupAnim);
	}

	public void LayoutControls()
	{
		Vector2 vector = Size.XY();
		LButton.SetDesignSize(20f, vector.Y);
		RButton.SetDesignSize(20f, vector.Y);
		MButton.SetDesignSize(vector.X - 40f, vector.Y);
		RButton.SetDesignPosition(vector.X - 20f, 0f);
	}

	public override void AnchorChildren()
	{
		LayoutControls();
		base.AnchorChildren();
	}

	public override void Unload()
	{
		if (Popup?.Canvas != null)
		{
			Canvas?.RemoveLater(Popup);
		}
		base.Unload();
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

	public void AddItems(params object[] arr)
	{
		if (arr != null && arr.Length != 0 && (arr.Length != 1 || arr[0] != null))
		{
			Items.AddRange(arr);
			BuildPopup();
		}
	}

	public void RemoveItem(object obj)
	{
		Items.Remove(obj);
		BuildPopup();
	}

	public void SelectItem(object obj, bool raiseEvent = true)
	{
		bool flag = SelectedItem != obj;
		SelectedItem = obj;
		MButton.SetText(SelectedFieldText);
		PopupListbox.SelectItemByValue(SelectedItem, raiseevent: false);
		if ((raiseEvent & flag) && OnSelectedItemChanged != null)
		{
			OnSelectedItemChanged(this);
		}
	}

	public void BuildPopup()
	{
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
		float th;
		float tp;
		if (Popup.Parent == null)
		{
			Vector3 vector = ClientToCanvas(Vector3.Zero);
			float x = vector.X - PopupPadding.X;
			Vector3 designPosition = new Vector3(x, 0f, 0f);
			float y = Canvas.Control.Size.Y;
			float x2 = Math.Max(Size.X + PopupPadding.X * 2f, 150f);
			Popup.Alpha = 0f;
			Popup.SetDesignSize(x2, y);
			Popup.SetDesignPosition(designPosition);
			PopupAnim.PopupVisible = true;
			th = y - PopupPadding.Y * 2f;
			tp = vector.Y + Size.Y * 0.5f;
			float num = 0f;
			float num2 = Math.Min((float)Items.Count * PopupListbox.ItemSize.Y + num, th);
			float num3 = getContentPosition(num2);
			PopupListbox.SetDesignSize(Size.X, num2 - num);
			PopupListbox.SetDesignPosition(PopupPadding.X, PopupPadding.Y + num3 + num);
			PopupListbox.ScrollIntoView(PopupListbox.SelectedItem);
			PopupListbox.SelectItemByValue(SelectedItem, raiseevent: false);
			Canvas?.Control.Add(Popup);
			Popup.Focus();
		}
		float getContentPosition(float contentHeight)
		{
			float num4 = tp - contentHeight * 0.5f;
			if (num4 + contentHeight > th)
			{
				num4 = th - contentHeight;
			}
			if (num4 < 0f)
			{
				num4 = 0f;
			}
			return num4;
		}
	}

	public void HidePopup()
	{
		PopupAnim.PopupVisible = false;
	}

	private void LButton_OnClick(UIControl control, int button)
	{
		if (!PopupAnim.PopupVisible && PopupListbox != null)
		{
			PopupListbox.SelectNextItem(-1);
		}
	}

	private void RButton_OnClick(UIControl control, int button)
	{
		if (!PopupAnim.PopupVisible && PopupListbox != null)
		{
			PopupListbox.SelectNextItem(1);
		}
	}

	private void MButton_OnClick(UIControl control, int button)
	{
		ShowPopup();
	}

	private void MButton_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		if (key.Pressed)
		{
			switch (key.Key)
			{
			case InputKeys.Up:
				PopupListbox.SelectNextItem(-1);
				break;
			case InputKeys.Down:
				PopupListbox.SelectNextItem(1);
				break;
			case InputKeys.Left:
				PopupListbox.SelectNextItem(-1);
				break;
			case InputKeys.Right:
				PopupListbox.SelectNextItem(1);
				break;
			}
		}
	}

	private void MButton_OnScroll(UIControl control, float value)
	{
		if ((AllowScrollChange || MButton.Focused) && !PopupAnim.PopupVisible && PopupListbox != null)
		{
			int dir = ((!(value > 0f)) ? 1 : (-1));
			PopupListbox.SelectNextItem(dir);
		}
	}

	private void PopupListbox_OnItemSelected(UIControl control)
	{
		object selectedValue = PopupListbox.SelectedValue;
		if (selectedValue != null)
		{
			SelectItem(selectedValue);
			HidePopup();
			if (!LButton.Focused && !RButton.Focused)
			{
				MButton.Focus();
			}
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

	public void SetTextAlign(UITextAlign textAlign, Vector2 textOffset)
	{
		if (MButton != null)
		{
			MButton.TextAlign = textAlign;
			MButton.TextOffset = textOffset;
		}
	}

	public void SetAllowScrollChange(bool allow)
	{
		AllowScrollChange = allow;
		MButton.CanScroll = allow;
	}
}
