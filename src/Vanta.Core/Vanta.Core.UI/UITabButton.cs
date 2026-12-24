using System;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UITabButton : UIButton
{
	public UITabStrip TabStrip;

	public UIText VerticalText;

	public UITabButton(UITabStrip ts, string text, bool selected)
		: base(ts.IsVertical ? null : text)
	{
		TabStrip = ts;
		Anchor = UIAnchor.Left | UIAnchor.Top;
		if (ts.IsVertical)
		{
			VerticalText = new UIText(text);
			Add(VerticalText);
		}
		UIText uIText = (ts.IsVertical ? VerticalText : this);
		if (ts.TabButtonAutoSize)
		{
			uIText.TextAlign = UITextAlign.Left;
			uIText.TextOffset = ts.TabButtonTextAutoOffset;
			uIText.TextAutoSizePadding = ts.TabButtonTextAutoPadding;
			uIText.TextAutoSize = true;
		}
		Layout();
		if (ts.TabButtonTextShadow)
		{
			int num = 1;
			Vector2 vector3 = ((!ts.IsVertical) ? new Vector2(num, num) : (ts.VerticalRotateRight ? new Vector2(num, -num) : new Vector2(-num, num)));
			uIText.TextShadow = true;
			uIText.TextShadowOffset = uIText.TextOffset + vector3;
			uIText.TextShadowColour = new ColourF(0f, 0f, 0f, 0.2f);
		}
		SetSelectedColours(selected);
	}

	/// <summary>Fits the button to its text in the language shown.</summary>
	public void Layout()
	{
		UITabStrip ts = TabStrip;
		UIText uIText = (ts.IsVertical ? VerticalText : this);
		if (ts.TabButtonAutoSize)
		{
			// The size of the text before would limit the new one.
			uIText.SetDesignSize(0f, 0f);
			uIText.AutoSizeForText();
		}
		else
		{
			SetDesignSize(ts.TabButtonSize.X, ts.TabButtonSize.Y);
			if (ts.IsVertical)
			{
				uIText.SetDesignSize(Size.X, Size.Y);
			}
		}
		if (ts.IsVertical)
		{
			Vector3 vector = (ts.TabButtonAutoSize ? uIText.Size : Size);
			Vector2 vector2 = (ts.VerticalRotateRight ? new Vector2(vector.Y, 0f) : new Vector2(0f, vector.X));
			Matrix4x4 t = Matrix4x4.CreateRotationZ(ts.VerticalRotateRight ? ((float)Math.PI / 2f) : (-(float)Math.PI / 2f));
			VerticalText.SetTransform(in t);
			VerticalText.SetDesignPosition(vector2.X, vector2.Y);
			if (ts.TabButtonAutoSize)
			{
				SetDesignSize(vector.Y, vector.X);
			}
		}
	}

	public void SetSelectedColours(bool selected)
	{
		UITabStrip tabStrip = TabStrip;
		SetButtonColour(selected ? tabStrip.TabOnColour : tabStrip.TabOffColour);
		ForeColour = (selected ? tabStrip.TabOnTextColour : tabStrip.TabOffTextColour);
		if (VerticalText != null)
		{
			VerticalText.ForeColour = ForeColour;
		}
	}
}
