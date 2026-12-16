using System;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIInputHint : UIControl
{
	public InputManager Input;

	public UIControl KeyBacking;

	public UIControl HoldBacking;

	public UIText KeyText;

	public UIText HintText;

	public string InputID;

	public bool InputHold;

	public UIInputHint(string inputID, string text, InputManager input)
	{
		Input = input;
		DrawBacking = true;
		BackColour = new ColourF(0f, 0f, 0f, 0.5f);
		SetInputID(inputID);
		KeyBacking = new UIControl();
		KeyBacking.DrawBacking = true;
		KeyBacking.BackColour = new ColourF(1f, 1f, 1f, 0.8f);
		Add(KeyBacking);
		HoldBacking = new UIControl();
		HoldBacking.Visible = InputHold;
		HoldBacking.DrawBacking = true;
		HoldBacking.BackColour = new ColourF(UITextEdit.SelectionColourSetting.GetVector4());
		Add(HoldBacking);
		KeyText = new UIText(GetInputText(InputID), autosize: true);
		KeyText.ForeColour = Colour.Black;
		KeyText.TextThresholds = new Vector2(0.3f, 0.7f);
		Add(KeyText);
		HintText = new UIText(text, autosize: true);
		HintText.ForeColour = Colour.White;
		Add(HintText);
		UpdateLayout();
	}

	public void SetInputID(string inputID)
	{
		if (inputID.EndsWith("(Hold)", StringComparison.InvariantCultureIgnoreCase))
		{
			InputID = inputID.Substring(0, inputID.Length - 6).Trim();
			InputHold = true;
		}
		else
		{
			InputID = inputID;
			InputHold = false;
			if (HoldBacking != null)
			{
				HoldBacking.Visible = false;
			}
		}
		SetNeedsUpdate(InputHold);
	}

	public override void Update()
	{
		base.Update();
		if (!InputHold || Input == null)
		{
			HoldBacking.Visible = false;
			HoldBacking.SetDesignSize(0f, 0f);
			return;
		}
		float buttonHoldProgress = Input.GetState(InputID).ButtonHoldProgress;
		Vector3 designSize = KeyBacking.DesignSize;
		HoldBacking.Visible = buttonHoldProgress > 0f;
		HoldBacking.SetDesignSize(designSize.X * buttonHoldProgress, designSize.Y);
	}

	public void UpdateLayout()
	{
		float num = MathF.Max(26f, KeyText.Size.X + 5f);
		float num2 = MathF.Max(26f, HintText.Size.X + 5f);
		float x = MathF.Max(2f, (26f - KeyText.Size.X) * 0.5f);
		SetDesignSize(num + num2 + 10f, 26f);
		KeyBacking.SetDesignSize(num, 26f);
		KeyBacking.SetDesignPosition(0f, 0f);
		KeyText.SetDesignPosition(x, 3f);
		HintText.SetDesignPosition(num + 10f, 3f);
	}

	public void UpdateHint(string inputID, string text)
	{
		SetInputID(inputID);
		KeyText.SetText(GetInputText(InputID));
		HintText.SetText(text);
		UpdateLayout();
	}

	public string GetInputText(string id)
	{
		bool forGamepad = false;
		string text = InputBinding.GetHintString(id, forGamepad);
		if (InputHold)
		{
			text += " (Hold)";
		}
		return text;
	}
}
