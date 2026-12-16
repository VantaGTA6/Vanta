using System;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerSpeedometer : UIControl
{
	public int SpeedValue;

	public UIText SpeedIndicator;

	public UIText SpeedUnitsIndicator;

	public static Setting SpeedUnitsSetting = Settings.Register("PlayerUI.SpeedUnits", SettingType.String, "kph");

	public PlayerSpeedometer()
	{
		Visible = false;
		Anchor = UIAnchor.Right | UIAnchor.Bottom;
		SetDesignSize(50f, 50f);
		SetDesignPosition(1700f, 1000f);
		SpeedIndicator = new UIText();
		SpeedIndicator.SetDesignSize(50f, 50f);
		SpeedIndicator.SetDesignPosition(0f, 0f);
		SpeedIndicator.Anchor = UIAnchor.Right | UIAnchor.Top;
		SpeedIndicator.DrawBacking = false;
		SpeedIndicator.ForeColour = new ColourF(1f);
		SpeedIndicator.Font = UIFont.LargeFont;
		SpeedIndicator.Text = "0";
		SpeedIndicator.TextAlign = UITextAlign.Right;
		SpeedIndicator.TextShadow = true;
		Add(SpeedIndicator);
		SpeedUnitsIndicator = new UIText();
		SpeedUnitsIndicator.SetDesignSize(20f, 20f);
		SpeedUnitsIndicator.SetDesignPosition(55f, UIFont.SmallFont.GetBaselineOffset(UIFont.LargeFont));
		SpeedUnitsIndicator.DrawBacking = false;
		SpeedUnitsIndicator.ForeColour = new ColourF(1f);
		SpeedUnitsIndicator.Font = UIFont.SmallFont;
		SpeedUnitsIndicator.Text = SpeedUnitsSetting.GetString();
		SpeedUnitsIndicator.TextShadow = true;
		Add(SpeedUnitsIndicator);
	}

	public virtual void ShowSpeedometer(bool show)
	{
		Visible = show;
	}

	public virtual void UpdateSpeedometer(float velms)
	{
		float num = 1f;
		string text = SpeedUnitsSetting.GetString();
		if (!(text == "kph"))
		{
			if (text == "mph")
			{
				num = 2.237136f;
			}
		}
		else
		{
			num = 3.6f;
		}
		int num2 = (int)Math.Round(num * velms);
		if (SpeedValue != num2)
		{
			UpdateSpeedometer(num2.ToString(), text, num2);
		}
	}

	public void UpdateSpeedometer(string speed, string units, int speedVal)
	{
		SpeedIndicator.SetText(speed);
		SpeedUnitsIndicator.SetText(units);
		SpeedValue = speedVal;
	}
}
