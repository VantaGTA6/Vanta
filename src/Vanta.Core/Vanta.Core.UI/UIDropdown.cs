using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIDropdown : UIControl
{
	public class DropdownShowHideAnim : UIAnim
	{
		public UIDropdown Dropdown;

		public bool WasVisible;

		public bool Showing;

		public bool Hiding;

		public float ShowSpeed = 8f;

		public float HideSpeed = 4f;

		public float ShowValue;

		public float HideValue;

		public DropdownShowHideAnim(UIDropdown dropdown)
			: base(dropdown, 0f)
		{
			Dropdown = dropdown;
		}

		public override void Update()
		{
			float elapsedTime = Control.Canvas.ElapsedTime;
			UIListbox listbox = Dropdown.Listbox;
			bool dropdownVisible = Dropdown.DropdownVisible;
			if (dropdownVisible && !WasVisible)
			{
				Showing = true;
			}
			if (!dropdownVisible && WasVisible)
			{
				Hiding = true;
			}
			if (Showing)
			{
				ShowValue += ShowSpeed * elapsedTime;
				if (ShowValue > 1f)
				{
					ShowValue = 1f;
				}
				Vector3 designSize = listbox.DesignSize;
				designSize.Y *= ShowValue;
				listbox.Size = designSize;
			}
			if (Hiding)
			{
				HideValue += HideSpeed * elapsedTime;
				listbox.Alpha = FloatUtil.Saturate(1f - HideValue);
				if (HideValue >= 1f)
				{
					Hiding = false;
					HideValue = 1f;
					ShowValue = 0f;
					Control.Canvas?.RemoveLater(listbox);
				}
			}
			else
			{
				listbox.Alpha = 1f;
			}
			if (listbox.Parent == null)
			{
				Showing = false;
				Hiding = false;
				ShowValue = 0f;
				HideValue = 0f;
			}
			WasVisible = dropdownVisible;
		}
	}

	public UIButton Button;

	public UIControl Arrow;

	public UIListbox Listbox;

	public UITextEdit Textbox;

	public List<object> Items = new List<object>();

	public float DropdownMinWidth = 100f;

	public float DropdownMaxHeight = 200f;

	public bool DropdownVisible;

	public bool AutoFillTextbox = true;

	public object SelectedItem;

	public string SelectedText => SelectedItem?.ToString() ?? "";

	public event UIControlEventHandler OnSelectedItemChanged;

	public UIDropdown(bool typable = false)
	{
		Button = new UIButton("");
		Button.TextAlign = UITextAlign.Left;
		Button.TextOffset = new Vector2(3f, 1f);
		Button.ClipChildren = true;
		Button.CanScrollWhenFocused = true;
		Button.CaptureKeyStrokes = true;
		Button.OnClick += Button_OnClick;
		Button.OnScroll += Button_OnScroll;
		Button.OnKeyStroke += Button_OnKeyStroke;
		Add(Button);
		Arrow = new UIControl();
		Arrow.Texture = UIIcons.DropdownArrow.Down;
		Arrow.TextureMode = UITextureMode.DistanceField;
		Arrow.DrawBacking = true;
		Arrow.BackColour = new ColourF(0f, 0f, 0f, 1f);
		Button.Add(Arrow);
		if (typable)
		{
			Textbox = new UITextEdit();
			Textbox.SetText("");
			Textbox.HoverAnimColour.OffColour = new ColourF(0f, 0f, 0f, 0f);
			Textbox.HoverAnimColour.OnColour = new ColourF(0f, 0f, 0f, 0.1f);
			Textbox.CanScrollWhenFocused = true;
			Textbox.OnClick += Textbox_OnClick;
			Textbox.OnScroll += Textbox_OnScroll;
			Textbox.OnKeyStroke += Textbox_OnKeyStroke;
			Textbox.OnTextChanged += Textbox_OnTextChanged;
			Textbox.BackspaceIgnoreSelection = true;
			Button.Add(Textbox);
		}
		SetDesignSize(200f, 20f);
		Listbox = new UIListbox(vertical: true, animate: false);
		Listbox.SortOrder = 1000000000;
		Listbox.BackColour = new ColourF(0f, 0f, 0f, 0.9f);
		Listbox.SetDesignSize(150f, 20f);
		Listbox.OnItemSelected += Listbox_OnItemSelected;
		SetAnims(new DropdownShowHideAnim(this));
	}

	public void LayoutControls()
	{
		Vector2 vector = Size.XY();
		Button.SetDesignSize(vector.X, vector.Y);
		Button.SetDesignPosition(0f, 0f);
		Arrow.SetDesignSize(14f, 14f);
		Arrow.SetDesignPosition(vector.X - 17f, 2f);
		if (Textbox != null)
		{
			Textbox.SetDesignSize(vector.X - 20f, vector.Y);
			Textbox.SetDesignPosition(0f, 0f);
		}
	}

	public override void AnchorChildren()
	{
		LayoutControls();
		base.AnchorChildren();
	}

	public override void Unload()
	{
		if (Listbox?.Canvas != null)
		{
			Canvas?.RemoveLater(Listbox);
		}
		base.Unload();
	}

	public void ClearItems()
	{
		SelectItem(null);
		Items.Clear();
		BuildDropdown();
	}

	public void AddItem(object obj, bool select = false)
	{
		Items.Add(obj);
		BuildDropdown();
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
			BuildDropdown();
		}
	}

	public void RemoveItem(object obj)
	{
		Items.Remove(obj);
		BuildDropdown();
	}

	public void SelectItem(object obj, bool raiseEvent = true)
	{
		bool flag = SelectedItem != obj;
		SelectedItem = obj;
		if (Textbox != null)
		{
			Textbox.SetText(SelectedText, setsel: true, canundo: false, raiseevent: false);
		}
		else
		{
			Button.SetText(SelectedText);
		}
		Listbox.SelectItemByValue(SelectedItem, raiseevent: false);
		if ((raiseEvent & flag) && OnSelectedItemChanged != null)
		{
			OnSelectedItemChanged(this);
		}
	}

	public bool ContainsItem(object obj)
	{
		return Listbox.FindItem(obj) != null;
	}

	private void Button_OnClick(UIControl control, int button)
	{
		if (Listbox.Parent != null)
		{
			HideDropdown();
		}
		else
		{
			ShowDropdown();
		}
	}

	private void Button_OnScroll(UIControl control, float value)
	{
		if (!DropdownVisible && Button.Focused)
		{
			int dir = ((!(value > 0f)) ? 1 : (-1));
			Listbox.SelectNextItem(dir);
		}
	}

	private void Button_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		if (key.Pressed)
		{
			if (key.Key == InputKeys.Up)
			{
				Listbox.SelectNextItem(-1);
			}
			if (key.Key == InputKeys.Down)
			{
				Listbox.SelectNextItem(1);
			}
		}
	}

	private void Listbox_OnItemSelected(UIControl control)
	{
		SelectItem(Listbox.SelectedValue);
		HideDropdown();
		if (Textbox == null || !Textbox.Focused)
		{
			Button.Focus();
		}
	}

	private void Textbox_OnClick(UIControl control, int button)
	{
		if (Textbox.SelectionStart == Textbox.SelectionEnd && Textbox.CaretPos >= Textbox.Text.Length)
		{
			Textbox.SelectAll();
		}
	}

	private void Textbox_OnScroll(UIControl control, float value)
	{
		if (!DropdownVisible && Textbox.Focused)
		{
			int dir = ((!(value > 0f)) ? 1 : (-1));
			Listbox.SelectNextItem(dir);
		}
	}

	private void Textbox_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		if (key.Pressed)
		{
			if (key.Key == InputKeys.Up)
			{
				Listbox.SelectNextItem(-1);
			}
			if (key.Key == InputKeys.Down)
			{
				Listbox.SelectNextItem(1);
			}
		}
	}

	private void Textbox_OnTextChanged(UIControl control)
	{
		if (!AutoFillTextbox)
		{
			return;
		}
		string text = Textbox.Text;
		UIListboxItem uIListboxItem = Listbox?.FindItem(text);
		if (uIListboxItem != null)
		{
			string text2 = uIListboxItem.Text?.Text ?? uIListboxItem.Value?.ToString() ?? text;
			int caretPos = Textbox.CaretPos;
			int length = text2.Length;
			Textbox.SetText(text2, setsel: false, canundo: false, raiseevent: false);
			Textbox.SetSelection(length, caretPos);
			if (uIListboxItem.Value != SelectedItem)
			{
				Listbox.SelectItem(uIListboxItem, raiseevent: false);
				Listbox.ScrollIntoView(uIListboxItem);
				SelectedItem = uIListboxItem.Value;
				if (OnSelectedItemChanged != null)
				{
					OnSelectedItemChanged(this);
				}
			}
		}
		else if (text != SelectedText)
		{
			SelectedItem = text;
			if (OnSelectedItemChanged != null)
			{
				OnSelectedItemChanged(this);
			}
		}
	}

	public void SetSelectedText(string text)
	{
		Textbox?.SetText(text, setsel: true, canundo: false);
	}

	public void BuildDropdown()
	{
		Listbox.ClearItems();
		Listbox.AddItems(Items);
		Listbox.SelectItemByValue(SelectedItem, raiseevent: false);
	}

	public void ShowDropdown()
	{
		if (Listbox.Parent == null)
		{
			DropdownVisible = true;
			Vector3 vector = ClientToCanvas(new Vector3(0f, Size.Y, 0f));
			Vector2 itemSize = Listbox.ItemSize;
			float num = Math.Min((float)Math.Max(1, Items.Count) * itemSize.Y, DropdownMaxHeight);
			float num2 = Math.Max(Size.X, DropdownMinWidth);
			Vector3 size = Canvas.Control.Size;
			float x = Math.Min(Math.Max(vector.X, 0f), size.X - num2);
			float y = Math.Min(Math.Max(vector.Y, 0f), size.Y - num);
			vector = new Vector3(x, y, vector.Z);
			Listbox.Alpha = 0f;
			Listbox.SetDesignSize(num2, num);
			Listbox.SetDesignPosition(vector);
			Listbox.ScrollIntoView(Listbox.SelectedItem);
			Canvas?.Control.Add(Listbox);
			Listbox.Focus();
		}
	}

	public void HideDropdown()
	{
		DropdownVisible = false;
	}

	public override void RenderThreadSync()
	{
		base.RenderThreadSync();
		if (!Focused && Listbox.Parent != null && !Listbox.Focused)
		{
			HideDropdown();
		}
	}
}
