using System;
using System.Globalization;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UISlider : UIControl
{
	public delegate void UISliderValueChangeHandler(float value);

	public UIButton UpButton;

	public UIButton DownButton;

	public UIButton SliderButton;

	public UIButton SliderTrack;

	public UIText ValueLabel;

	public float Value = 50f;

	public float Minimum;

	public float Maximum = 100f;

	public float SmallIncrement = 1f;

	public float LargeIncrement = 10f;

	public float ScrollIncrement = 3f;

	public float SliderSize = 60f;

	public float MaxSliderOffset;

	public bool SnapToIncrement;

	public bool SnapToPowerTwo;

	public bool IsVertical;

	public bool ReverseScroll;

	public bool ShowButtons;

	public bool ShowValue;

	public string NumberFormat = "F0";

	private bool LabelUpdate = true;

	public event UISliderValueChangeHandler OnValueChanged;

	public UISlider(bool vertical = false, bool buttons = true, bool showvalue = true)
	{
		IsVertical = vertical;
		ShowButtons = buttons;
		ShowValue = showvalue;
		SliderButton = new UIButton("");
		SliderButton.CanDrag = true;
		SliderButton.CanScroll = true;
		SliderButton.FocusAnimColour.OffColour = new ColourF(0.05f);
		SliderButton.OnScroll += SliderTrack_OnScroll;
		SliderTrack = new UIButton("", animate: false);
		SliderTrack.Anchor = UIAnchor.All;
		SliderTrack.CanScroll = true;
		SliderTrack.SetAnims(new UIHoverAnimColour(SliderTrack)
		{
			OnColour = new ColourF(1f, 1f, 1f, 0.03f)
		});
		SliderTrack.OnClick += SliderTrack_OnClick;
		SliderTrack.OnScroll += SliderTrack_OnScroll;
		if (ShowButtons)
		{
			UpButton = new UIButton("+");
			UpButton.Anchor = UIAnchor.Right | UIAnchor.Bottom;
			UpButton.TextOffset = Vector2.Zero;
			UpButton.OnClick += UpButton_OnClick;
			DownButton = new UIButton("-");
			DownButton.TextOffset = Vector2.Zero;
			DownButton.OnClick += DownButton_OnClick;
		}
		if (ShowValue)
		{
			ValueLabel = new UIText();
			ValueLabel.Anchor = UIAnchor.Right | UIAnchor.Bottom;
			ValueLabel.ForeColour = ColourF.White;
			ValueLabel.TextOffset = new Vector2(5f, 0f);
			ValueLabel.TextOverflow = true;
		}
		BackColour = new ColourF(0.1f, 0.1f, 0.1f, 0.5f);
		DrawBacking = true;
		SetSliderSize(20f, 300f, SliderSize);
		Add(SliderTrack);
		SliderTrack.Add(SliderButton);
		if (ShowButtons)
		{
			Add(UpButton);
			Add(DownButton);
		}
		if (ShowValue)
		{
			Add(ValueLabel);
		}
	}

	public void SetSliderSize(float width, float length, float slidersize)
	{
		SliderSize = slidersize;
		bool isVertical = IsVertical;
		float num = (ShowButtons ? (length - width * 2f) : length);
		float num2 = (ShowButtons ? width : 0f);
		float x = (isVertical ? width : length);
		float y = (isVertical ? length : width);
		SetDesignSize(x, y);
		SliderButton.SetDesignSize(isVertical ? width : SliderSize, isVertical ? SliderSize : width);
		SliderButton.SetDesignPosition(0f, 0f);
		SliderTrack.SetDesignSize(isVertical ? width : num, isVertical ? num : width);
		SliderTrack.SetDesignPosition(isVertical ? 0f : num2, isVertical ? num2 : 0f);
		if (ShowButtons)
		{
			UpButton.SetDesignSize(width, width);
			UpButton.SetDesignPosition(isVertical ? 0f : (length - width), 0f);
			DownButton.SetDesignSize(width, width);
			DownButton.SetDesignPosition(0f, isVertical ? (length - width) : 0f);
		}
		if (ShowValue)
		{
			ValueLabel.SetDesignSize(isVertical ? width : (width * 2f), width * 2f);
			ValueLabel.SetDesignPosition(isVertical ? 0f : length, isVertical ? length : 0f);
		}
		UpdateSliderPosition();
	}

	public void UpdateValueLabel()
	{
		if (ValueLabel != null)
		{
			string text = Value.ToString(NumberFormat, CultureInfo.InvariantCulture);
			ValueLabel.SetText(text);
		}
	}

	public void UpdateSliderPosition()
	{
		if (SliderTrack != null && SliderButton != null)
		{
			float num = GetTrackLength() * FloatUtil.Saturate((Value - Minimum) / (Maximum - Minimum));
			float x = (IsVertical ? 0f : num);
			float y = (IsVertical ? num : 0f);
			SliderButton.SetDesignPosition(x, y);
		}
	}

	public void SetValue(float v, bool raiseEvent = true)
	{
		if (Value != v)
		{
			Value = v;
			LabelUpdate = true;
			UpdateSliderPosition();
			if (raiseEvent)
			{
				RaiseValueChanged();
			}
		}
	}

	private void RaiseValueChanged()
	{
		if (OnValueChanged != null)
		{
			OnValueChanged(Value);
		}
	}

	private float GetTrackLength()
	{
		Vector3 size = SliderTrack.Size;
		float val = (IsVertical ? (size.Y - SliderSize) : (size.X - SliderSize));
		return Math.Max(1f, val);
	}

	private float EnsureValueMultiple(float v)
	{
		if (v <= Minimum)
		{
			return Minimum;
		}
		if (v >= Maximum)
		{
			return Maximum;
		}
		float num = (v - Minimum) % SmallIncrement;
		return v - num;
	}

	public override void RenderThreadSync()
	{
		if (SliderButton.Dragging && SliderButton.Position != SliderButton.DragPosition)
		{
			Vector3 dragPosition = SliderButton.DragPosition;
			float num = (IsVertical ? dragPosition.Y : dragPosition.X);
			float trackLength = GetTrackLength();
			float num2 = FloatUtil.Saturate(num / trackLength);
			float num3 = EnsureValueMultiple(Minimum + num2 * (Maximum - Minimum));
			if (num3 != Value)
			{
				Value = num3;
				LabelUpdate = true;
				RaiseValueChanged();
			}
		}
		if (LabelUpdate)
		{
			UpdateValueLabel();
			LabelUpdate = false;
		}
		base.RenderThreadSync();
	}

	public override void AnchorChildren()
	{
		base.AnchorChildren();
		UpdateSliderPosition();
	}

	private void DownButton_OnClick(UIControl control, int button)
	{
		SetValue(Math.Max(Minimum, Value - SmallIncrement));
	}

	private void UpButton_OnClick(UIControl control, int button)
	{
		SetValue(Math.Min(Maximum, Value + SmallIncrement));
	}

	private void SliderTrack_OnClick(UIControl control, int button)
	{
		Vector2 clientMousePosition = SliderTrack.GetClientMousePosition();
		float num = GetTrackLength() * FloatUtil.Saturate((Value - Minimum) / (Maximum - Minimum)) + SliderSize * 0.5f;
		if ((IsVertical ? clientMousePosition.Y : clientMousePosition.X) > num)
		{
			SetValue(Math.Min(Maximum, Value + LargeIncrement));
		}
		else
		{
			SetValue(Math.Max(Minimum, Value - LargeIncrement));
		}
	}

	private void SliderTrack_OnScroll(UIControl control, float value)
	{
		float num = value * ScrollIncrement * (float)((!ReverseScroll) ? 1 : (-1));
		float v = EnsureValueMultiple(Value + num);
		SetValue(v);
	}
}
