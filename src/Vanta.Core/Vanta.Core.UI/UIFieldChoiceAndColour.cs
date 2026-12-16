using System;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFieldChoiceAndColour : UIFieldChoicebox
{
	public UIButton ColourButton;

	public ColourF ColourVal;

	public Action<ColourF> ColourChanged;

	public UIFieldChoiceAndColour(string name, string defaultVal, ColourF defaultCol, params string[] choices)
		: base(name, defaultVal, choices)
	{
		Choicebox.SetDesignSize(ControlWidth - 25, ControlHeight);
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
				if (ColourChanged != null)
				{
					ColourChanged(c);
				}
			}
		});
	}
}
