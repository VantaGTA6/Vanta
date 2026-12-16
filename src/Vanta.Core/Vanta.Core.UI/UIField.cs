using Vanta.Core.Engine;

namespace Vanta.Core.UI;

public class UIField : UIControl
{
	public UIText NameText;

	public UIFont Font = UIFont.SmallFont;

	public int OuterHeight = 20;

	public int OuterWidth = 300;

	public int ControlWidth = 180;

	public int ControlHeight = 20;

	public int ControlTop;

	public int ControlLeft = 115;

	public UIAnchor ControlAnchor = UIAnchor.Right | UIAnchor.LeftFrac;

	public UIAnchor NameAnchor = UIAnchor.Left | UIAnchor.RightFrac;

	public int NameWidth = 110;

	public int SidePadding = 5;

	public int TextPadding = 1;

	public int TextHeight => Font.TextMetrics.tmHeight;

	public int TextAscent => Font.TextMetrics.tmAscent;

	public int TextDescent => Font.TextMetrics.tmDescent;

	public int TextBaseline => TextAscent + TextPadding;

	public UIField()
	{
		SetFont(UIFont.SmallFont);
	}

	public UIField(string name, bool textOnly = false)
	{
		SetFont(UIFont.SmallFont);
		if (string.IsNullOrEmpty(name) && !textOnly)
		{
			HideNameText();
		}
		else
		{
			AddNameText(name);
		}
		if (textOnly)
		{
			NameWidth = OuterWidth - SidePadding * 2;
			NameText.SetDesignSize(NameWidth, TextHeight);
			NameText.Anchor = UIAnchor.Left | UIAnchor.Right;
		}
	}

	public void SetFont(UIFont font)
	{
		Font = font;
		SetDesignSize(OuterWidth, OuterHeight);
	}

	public void SetOuterHeight(int height)
	{
		OuterHeight = height;
		SetDesignSize(OuterWidth, OuterHeight);
		if (Parent is UIFlowbox uIFlowbox)
		{
			uIFlowbox.DoFlowLayout();
		}
	}

	public void SetNameWidth(int width)
	{
		NameWidth = width;
		NameText.SetDesignSize(NameWidth, TextHeight);
		ControlLeft = width + 5;
		ControlWidth = OuterWidth - SidePadding * 2 - NameWidth;
	}

	public void HideNameText()
	{
		ControlLeft = SidePadding;
		ControlWidth = OuterWidth - SidePadding * 2;
		ControlAnchor = UIAnchor.Left | UIAnchor.Right;
	}

	public void AddNameText(string text)
	{
		NameText = new UIText(text);
		NameText.Anchor = NameAnchor;
		NameText.TextAutoEllipsis = true;
		NameText.SetFont(Font);
		NameText.SetDesignSize(NameWidth, TextHeight);
		NameText.SetDesignPosition(SidePadding, TextPadding);
		Add(NameText);
	}

	public void SetNameText(string text)
	{
		NameText?.SetText(text);
	}

	public UIButton AddButton(string text, float x, float width, UIAnchor anchor = UIAnchor.None)
	{
		UIButton uIButton = new UIButton(text);
		uIButton.Anchor = ((anchor != UIAnchor.None) ? anchor : ((x != 0f) ? UIAnchor.Left : UIAnchor.LeftFrac));
		uIButton.SetDesignSize(width, ControlHeight);
		uIButton.SetDesignPosition((x == 0f) ? ((float)ControlLeft) : x, ControlTop);
		Add(uIButton);
		return uIButton;
	}

	public UIButton AddIconButton(Texture icon, float x, float y, string tooltip, UIAnchor anchor = UIAnchor.Right | UIAnchor.Top)
	{
		UIButton uIButton = new UIButton(icon, UITextureMode.DistanceField);
		uIButton.SetDesignPosition(x, y);
		uIButton.Anchor = anchor;
		uIButton.ToolTipText = tooltip;
		Add(uIButton);
		return uIButton;
	}

	public UINumEdit AddNumEdit(string text, decimal defaultVal, string unitsText, bool buttonsVisible = true)
	{
		UINumEdit uINumEdit = new UINumEdit(buttonsVisible);
		uINumEdit.Anchor = ControlAnchor;
		uINumEdit.SetDesignSize(ControlWidth, ControlHeight);
		uINumEdit.SetDesignPosition(ControlLeft, ControlTop);
		uINumEdit.SetValue(defaultVal);
		Add(uINumEdit);
		if (text != null)
		{
			uINumEdit.SetFieldNameText(text);
		}
		if (unitsText != null)
		{
			uINumEdit.SetUnitsText(unitsText);
		}
		return uINumEdit;
	}

	public UITextEdit AddTextEdit(string text, bool multiline = false)
	{
		UITextEdit uITextEdit = new UITextEdit(multiline);
		uITextEdit.Anchor = ControlAnchor;
		uITextEdit.SetDesignSize(ControlWidth, ControlHeight);
		uITextEdit.SetDesignPosition(ControlLeft, ControlTop);
		uITextEdit.SetText(text, setsel: true, canundo: false, raiseevent: false);
		Add(uITextEdit);
		return uITextEdit;
	}

	public UIChoicebox AddChoicebox(params string[] items)
	{
		UIChoicebox uIChoicebox = new UIChoicebox();
		uIChoicebox.Anchor = ControlAnchor;
		uIChoicebox.SetDesignSize(ControlWidth, ControlHeight);
		uIChoicebox.SetDesignPosition(ControlLeft, ControlTop);
		uIChoicebox.AddItems(items);
		Add(uIChoicebox);
		return uIChoicebox;
	}

	public UIDropdown AddDropdown(bool typable, params string[] items)
	{
		UIDropdown uIDropdown = new UIDropdown(typable);
		uIDropdown.Anchor = ControlAnchor;
		uIDropdown.SetDesignSize(ControlWidth, ControlHeight);
		uIDropdown.SetDesignPosition(ControlLeft, ControlTop);
		uIDropdown.AddItems(items);
		Add(uIDropdown);
		return uIDropdown;
	}

	public UICheckbox AddCheckbox(string text = "Enabled")
	{
		UICheckbox uICheckbox = new UICheckbox(text);
		uICheckbox.Anchor = UIAnchor.LeftFrac;
		uICheckbox.SetDesignPosition(ControlLeft, TextPadding);
		Add(uICheckbox);
		return uICheckbox;
	}
}
