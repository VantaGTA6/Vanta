using System;
using System.Globalization;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.UI;

public class UINumEdit : UIControl
{
	public int DecimalPlaces = 5;

	public decimal Increment = 0.01m;

	public decimal MinValue;

	public decimal MaxValue;

	public decimal Value;

	public bool AllowDragChange = true;

	public bool AllowScrollChange;

	public string UnitsText;

	public string FieldNameText;

	public UIButton LButton;

	public UIButton RButton;

	public UIButton MButton;

	public UIText LText;

	public UITextEdit TextEdit;

	public UINumEdit NextNumEdit;

	public float DragDeadZoneSize = 3f;

	private bool DragValueChanged;

	private Vector2 DragMousePos;

	private string ValueFormatText = "0.#####";

	private bool ButtonsVisible = true;

	private bool TextEdited;

	public event UIControlEventHandler OnValueChanged;

	public event UIControlEventHandler OnValueDragBegin;

	public event UIControlEventHandler OnValueDragEnd;

	public UINumEdit(bool buttonsVisible = true)
	{
		ButtonsVisible = buttonsVisible;
		NeedsUpdate = true;
		UIControl uIControl = new UIControl();
		uIControl.Texture = UIIcons.DropdownArrow.Left;
		uIControl.TextureMode = UITextureMode.DistanceField;
		uIControl.DrawBacking = true;
		uIControl.BackColour = new ColourF(0f, 0f, 0f, 1f);
		uIControl.SetDesignSize(14f, 14f);
		uIControl.SetDesignPosition(2f, 2f);
		LButton = new UIButton("");
		LButton.SetDesignSize(20f, 20f);
		LButton.SetDesignPosition(0f, 0f);
		LButton.Add(uIControl);
		LButton.ClickAnimOffset.OffsetControl = uIControl;
		LButton.OnClick += LButton_OnClick;
		if (buttonsVisible)
		{
			Add(LButton);
		}
		UIControl uIControl2 = new UIControl();
		uIControl2.Texture = UIIcons.DropdownArrow.Right;
		uIControl2.TextureMode = UITextureMode.DistanceField;
		uIControl2.DrawBacking = true;
		uIControl2.BackColour = new ColourF(0f, 0f, 0f, 1f);
		uIControl2.SetDesignSize(14f, 14f);
		uIControl2.SetDesignPosition(2f, 2f);
		RButton = new UIButton("");
		RButton.SetDesignSize(20f, 20f);
		RButton.SetDesignPosition(180f, 0f);
		RButton.Add(uIControl2);
		RButton.ClickAnimOffset.OffsetControl = uIControl2;
		RButton.OnClick += RButton_OnClick;
		if (buttonsVisible)
		{
			Add(RButton);
		}
		MButton = new UIButton("0.000");
		MButton.SetDesignSize(160f, 20f);
		MButton.SetDesignPosition(20f, 0f);
		MButton.TextAlign = UITextAlign.Left;
		MButton.TextOffset = new Vector2(3f, 1f);
		MButton.TextRightPadding = Vector2.Zero;
		MButton.ClipChildren = true;
		MButton.CanScrollWhenFocused = true;
		MButton.CaptureKeyStrokes = true;
		MButton.DragNoLimit = true;
		MButton.MouseCursor = InputMouseCursor.SizeWE;
		MButton.ClickAnimOffset.OnOffset = Vector3.Zero;
		MButton.ClickAnimColour.OnColour = new ColourF(0.25f, 0.25f, 0.25f, 0.5f);
		MButton.OnClick += MButton_OnClick;
		MButton.OnScroll += MButton_OnScroll;
		MButton.OnKeyStroke += MButton_OnKeyStroke;
		MButton.OnDragBegin += MButton_OnDragBegin;
		MButton.OnDragContinue += MButton_OnDragContinue;
		MButton.OnDragEnd += MButton_OnDragEnd;
		Add(MButton);
		LText = new UIText();
		LText.SetDesignPosition(3f, 1f);
		LText.TextAutoSize = true;
		MButton.Add(LText);
		TextEdit = new UITextEdit();
		TextEdit.NumbersOnly = true;
		TextEdit.AllowUndo = false;
		TextEdit.SetDesignSize(160f, 20f);
		TextEdit.SetDesignPosition(20f, 0f);
		TextEdit.OnKeyStroke += TextEdit_OnKeyStroke;
		TextEdit.OnTextChanged += TextEdit_OnTextChanged;
		SetDesignSize(200f, 20f);
	}

	public override void AnchorChildren()
	{
		Vector2 vector = Size.XY();
		int num = (ButtonsVisible ? 20 : 0);
		int num2 = (ButtonsVisible ? 40 : 0);
		LButton.SetDesignSize(20f, vector.Y);
		RButton.SetDesignSize(20f, vector.Y);
		MButton.SetDesignSize(vector.X - (float)num2, vector.Y);
		TextEdit.SetDesignSize(vector.X - (float)num2, vector.Y);
		TextEdit.SetDesignPosition(num, 0f);
		MButton.SetDesignPosition(num, 0f);
		RButton.SetDesignPosition(vector.X - 20f, 0f);
	}

	public override void Update()
	{
		base.Update();
		if (TextEdit.Parent != null && !TextEdit.IsEditing)
		{
			HideTextEdit();
		}
	}

	public void SetMinMax(decimal min, decimal max)
	{
		MinValue = min;
		MaxValue = max;
		SetValue(Value);
	}

	public void SetDecimalPlaces(int dp)
	{
		DecimalPlaces = dp;
		ValueFormatText = "0." + new string('#', DecimalPlaces);
		TextEdit.NumberIntsOnly = dp == 0;
		UpdateDisplayText();
	}

	public void SetUnitsText(string units)
	{
		UnitsText = units;
		UpdateDisplayText();
	}

	public void SetFieldNameText(string fieldName)
	{
		FieldNameText = fieldName;
		LText.SetText(fieldName);
		Vector2 vector = LText.Font.MeasureText(LText.ShownText, UITextAlign.Left, Vector2.Zero, usewrapping: false, canoverflow: true, autoellipsis: false);
		MButton.TextOffset = new Vector2(vector.X + 3f, 1f);
		SetValueTextAlign(UITextAlign.Right);
	}

	public void SetValueTextAlign(UITextAlign align)
	{
		MButton.TextAlign = align;
		MButton.TextRightPadding = ((align == UITextAlign.Right) ? new Vector2(5f, 0f) : Vector2.Zero);
	}

	public void SetAllowDragChange(bool allow)
	{
		AllowDragChange = allow;
		MButton.MouseCursor = (allow ? InputMouseCursor.SizeWE : InputMouseCursor.Default);
	}

	public void SetValue(decimal val, bool raiseEvent = true)
	{
		if (MinValue != MaxValue)
		{
			val = Math.Max(MinValue, val);
			val = Math.Min(MaxValue, val);
		}
		bool flag = Value != val;
		Value = val;
		UpdateDisplayText();
		if ((raiseEvent & flag) && OnValueChanged != null)
		{
			OnValueChanged(this);
		}
	}

	public void SetValue(float val, bool raiseEvent = true)
	{
		SetValue((decimal)val, raiseEvent);
	}

	public void SetValue(int val, bool raiseEvent = true)
	{
		SetValue((decimal)val, raiseEvent);
	}

	public void IncrementValue(int dir)
	{
		SetValue(Value + Increment * (decimal)dir);
	}

	private void UpdateDisplayText()
	{
		string text = Value.ToString(ValueFormatText, CultureInfo.InvariantCulture);
		if (UnitsText != null)
		{
			text += UnitsText;
		}
		MButton.SetText(text);
	}

	private void ShowTextEdit()
	{
		if (TextEdit.Parent == null)
		{
			TextEdit.SetText(Value.ToString(CultureInfo.InvariantCulture));
			TextEdited = false;
			Add(TextEdit);
			TextEdit.Focus();
			TextEdit.SelectAll();
			MButton.Visible = false;
		}
	}

	private void HideTextEdit()
	{
		if (TextEdit.Parent != null)
		{
			bool focused = TextEdit.Focused;
			if (TextEdited)
			{
				decimal.TryParse(TextEdit.Text, out var result);
				SetValue(result);
			}
			Remove(TextEdit);
			MButton.Visible = true;
			if (focused)
			{
				MButton.Focus();
			}
		}
	}

	private void Paste()
	{
		string text = Clipboard.GetText();
		if (string.IsNullOrEmpty(text))
		{
			return;
		}
		string[] array = text.Split(',', ' ', '\t', '\n');
		if (array.Length <= 1)
		{
			return;
		}
		UINumEdit uINumEdit = this;
		UITextEdit uITextEdit = TextEdit;
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string text2 = array2[i]?.Trim();
			if (!string.IsNullOrEmpty(text2))
			{
				uITextEdit.SetText(text2);
				uINumEdit.HideTextEdit();
				uINumEdit = uINumEdit.NextNumEdit;
				uITextEdit = uINumEdit?.TextEdit;
				if (uITextEdit == null)
				{
					break;
				}
				uINumEdit.ShowTextEdit();
			}
		}
		if (uITextEdit != null)
		{
			uITextEdit.KeyStrokeHandled = true;
		}
	}

	private void LButton_OnClick(UIControl control, int button)
	{
		IncrementValue(-1);
	}

	private void RButton_OnClick(UIControl control, int button)
	{
		IncrementValue(1);
	}

	private void MButton_OnClick(UIControl control, int button)
	{
		if (!DragValueChanged)
		{
			ShowTextEdit();
		}
	}

	private void MButton_OnScroll(UIControl control, float value)
	{
		if (AllowScrollChange || MButton.Focused)
		{
			int dir = ((value > 0f) ? 1 : (-1));
			IncrementValue(dir);
		}
	}

	private void MButton_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		if (key.Pressed)
		{
			switch (key.Key)
			{
			case InputKeys.Up:
				IncrementValue(-1);
				break;
			case InputKeys.Down:
				IncrementValue(1);
				break;
			case InputKeys.Left:
				IncrementValue(-1);
				break;
			case InputKeys.Right:
				IncrementValue(1);
				break;
			case InputKeys.Return:
				ShowTextEdit();
				break;
			}
		}
	}

	private void MButton_OnDragBegin(UIControl control)
	{
		if (AllowDragChange)
		{
			DragMousePos = GetClientMousePosition();
			DragValueChanged = false;
		}
	}

	private void MButton_OnDragContinue(UIControl control)
	{
		if (!AllowDragChange)
		{
			return;
		}
		Vector2 clientMousePosition = GetClientMousePosition();
		float num = (clientMousePosition - DragMousePos).X;
		if (num == 0f)
		{
			return;
		}
		if (!DragValueChanged)
		{
			if (MathF.Abs(num) <= DragDeadZoneSize)
			{
				return;
			}
			DragValueChanged = true;
			num = FloatUtil.Clamp(num, -1f, 1f);
			if (OnValueDragBegin != null)
			{
				OnValueDragBegin(this);
			}
		}
		DragMousePos = clientMousePosition;
		IncrementValue((int)MathF.Round(num));
	}

	private void MButton_OnDragEnd(UIControl control)
	{
		if (AllowDragChange)
		{
			if (OnValueDragEnd != null)
			{
				OnValueDragEnd(this);
			}
			DragValueChanged = false;
		}
	}

	private void TextEdit_OnKeyStroke(UIControl control, in InputKeyStroke key)
	{
		if (!key.Pressed)
		{
			return;
		}
		switch (key.Key)
		{
		case InputKeys.Return:
		case InputKeys.Escape:
			HideTextEdit();
			break;
		case InputKeys.Tab:
		case InputKeys.Oemcomma:
			HideTextEdit();
			if (NextNumEdit != null)
			{
				NextNumEdit.TextEdit.KeyStrokeHandled = true;
				NextNumEdit.ShowTextEdit();
			}
			break;
		}
		if ((key.Modifier & InputKeys.Control) != 0 && key.Key == InputKeys.V)
		{
			Paste();
		}
	}

	private void TextEdit_OnTextChanged(UIControl control)
	{
		TextEdited = true;
	}
}
