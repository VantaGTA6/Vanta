using System;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldColour : UIFieldTextEdit
{
	public UIButton ColourButton;

	public ColourF ColourVal;

	public Action<ColourF> ColourChanged;

	public UIFieldColour(string name, ColourF defaultCol)
		: base(name, ValToString(in defaultCol))
	{
		TextEdit.SetDesignSize(ControlWidth - 25, ControlHeight);
		TextChanged = OnTextChanged;
		ColourVal = defaultCol;
		ColourButton = AddButton("", ControlLeft + ControlWidth - 20, 20f);
		ColourButton.SetButtonColour(in defaultCol);
		ColourButton.ToolTipText = "Choose " + name + " Colour...";
		ColourButton.Anchor = UIAnchor.Right | UIAnchor.Top;
		ColourButton.OnClick += ColourButton_OnClick;
	}

	private void ColourButton_OnClick(UIControl control, int button)
	{
		string text = "Choose " + NameText.Text + " Colour";
		Colour c = (Colour)ColourVal;
		string text2 = c.ToHexString();
		Commands.TryExecuteTask("PickColour", new string[2] { text, text2 }, (string result) =>
		{
			if (!string.IsNullOrEmpty(result))
			{
				c = Colour.FromHexString(result);
				ColourButton?.SetButtonColour((ColourF)c);
				ColourVal = c;
				SetValue(ValToString((ColourF)c), raiseEvent: false);
				if (ColourChanged != null)
				{
					ColourChanged(c);
				}
			}
		});
	}

	private void OnTextChanged(string text)
	{
		ColourF colour = (ColourVal = StringToVal(text));
		ColourButton?.SetButtonColour(in colour);
		if (ColourChanged != null)
		{
			ColourChanged(colour);
		}
	}

	private static string ValToString(in ColourF colour)
	{
		return ((Colour)colour).ToHexString();
	}

	private static ColourF StringToVal(string s)
	{
		return Colour.FromHexString(s).ToColourF();
	}
}
