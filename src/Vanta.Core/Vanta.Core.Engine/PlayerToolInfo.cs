using System;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerToolInfo : UIControl
{
	public PlayerUI UI;

	public UIControl ToolInputHints;

	public static Setting ShowToolHintsSetting = Settings.Register("PlayerUI.ShowToolHints", SettingType.Bool, true);

	public PlayerToolInfo(PlayerUI ui)
	{
		UI = ui;
		SetDesignSize(1920f, 1080f);
		Anchor = UIAnchor.All;
		ToolInputHints = new UIControl();
		ToolInputHints.SetDesignPosition(1600f, 700f);
		ToolInputHints.Anchor = UIAnchor.RightFrac | UIAnchor.BottomFrac;
		ToolInputHints.Visible = false;
		Add(ToolInputHints);
	}

	public virtual void UpdateToolInputHints(PlayerTool tool)
	{
		ToolInputHints.ClearChildren();
		(string, string)[] array = tool?.InputHints;
		if (array == null || !ShowToolHintsSetting.GetBool())
		{
			ToolInputHints.Visible = false;
			return;
		}
		InputManager input = UI.Player.Input;
		float num = 0f;
		(string, string)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			(string, string) tuple = array2[i];
			if (string.IsNullOrEmpty(tuple.Item1))
			{
				UIControl uIControl = new UIControl();
				uIControl.DrawBacking = true;
				uIControl.BackColour = new ColourF(0f, 0f, 0f, 0.5f);
				UIText uIText = new UIText(tuple.Item2, autosize: true);
				uIText.ForeColour = Colour.White;
				uIText.SetDesignPosition(2f, 3f);
				uIControl.SetDesignSize(uIText.Size.X + 5f, Math.Max(26f, uIText.Size.Y + 5f));
				uIControl.SetDesignPosition(uIControl.Size.X * -0.75f, num);
				uIControl.Add(uIText);
				ToolInputHints.Add(uIControl);
				num += uIControl.Size.Y + 5f;
			}
			else
			{
				UIInputHint uIInputHint = new UIInputHint(tuple.Item1, tuple.Item2, input);
				float x = 0f - uIInputHint.KeyBacking.Size.X;
				uIInputHint.SetDesignPosition(x, num);
				ToolInputHints.Add(uIInputHint);
				num += uIInputHint.Size.Y + 5f;
			}
		}
		ToolInputHints.Visible = true;
	}
}
