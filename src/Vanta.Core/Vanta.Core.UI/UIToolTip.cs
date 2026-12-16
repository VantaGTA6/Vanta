using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIToolTip : UIControl
{
	public UIText Text;

	public Vector2 OffsetFromMouse = new Vector2(0f, 22f);

	public UIToolTip()
	{
		Text = new UIText();
		Text.TextWrap = true;
		Text.TextOverflow = true;
		Text.TextAutoSize = true;
		Text.TextOffset = new Vector2(4f, 1f);
		Text.TextAutoSizePadding = new Vector2(4f, 3f);
		Text.SetDesignSize(400f, 100f);
		Text.SetDesignPosition(1f, 1f);
		Text.DrawBacking = true;
		Text.BackColour = ColourF.Black;
		Add(Text);
		DrawBacking = true;
		BackColour = new ColourF(1f, 1f, 1f, 0.5f);
		SortOrder = 1100000000;
	}

	public void SetToolTipText(string text)
	{
		if (!(Text.Text == text))
		{
			Text.SetDesignSize(400f, 100f);
			Text.SetText(text);
			SetDesignSize(Text.DesignSize + new Vector3(2f, 2f, 0f));
		}
	}

	public void ShowToolTip(UICanvas canvas)
	{
		Vector2 value = canvas.MousePosition + OffsetFromMouse;
		Vector3 size = Size;
		Vector2 value2 = canvas.Control.Size.XY() - size.XY();
		if (value.Y >= value2.Y)
		{
			value.Y = canvas.MousePosition.Y - size.Y - 5f;
		}
		value = Vector2.Max(value, Vector2.Zero);
		value = Vector2.Min(value, value2);
		SetDesignPosition(value.X, value.Y);
		if (Canvas == null)
		{
			canvas.Control.Add(this);
		}
	}

	public void HideToolTip()
	{
		if (Canvas != null)
		{
			Parent.Remove(this);
		}
	}

	public void AutoToolTipUpdate(UICanvas canvas)
	{
		List<UIControl> hoveredControls = canvas.HoveredControls;
		string text = null;
		for (int num = hoveredControls.Count - 1; num >= 0; num--)
		{
			UIControl uIControl = hoveredControls[num];
			if (uIControl is UIText { ToolTipText: var toolTipText })
			{
				if (toolTipText != null)
				{
					text = toolTipText;
					break;
				}
			}
			else if (uIControl != null && uIControl.CanFocus)
			{
				break;
			}
		}
		if (text != null)
		{
			SetToolTipText(text);
			ShowToolTip(canvas);
		}
		else
		{
			HideToolTip();
		}
	}
}
