using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsControlsInvertItem : MainMenuSettingsItem
{
	public UICheckbox MouseCheckbox;

	public UICheckbox LThumbCheckbox;

	public UICheckbox RThumbCheckbox;

	public MainMenuSettingsControlsInvertItem(MainMenuSettingsList list)
		: base(list)
	{
		AddTitle("Invert Y");
		float controlX = ControlX;
		MouseCheckbox = new UICheckbox("Invert Mouse Y");
		MouseCheckbox.SetDesignPosition(controlX, 5f);
		MouseCheckbox.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		MouseCheckbox.Checked = InputManager.MouseInvert.GetBool();
		Add(MouseCheckbox);
		controlX = list.DesignSize.X - list.RightPadding - 250f;
		UIControl uIControl = new UIControl();
		uIControl.SetDesignPosition(controlX, 0f);
		uIControl.SetDesignSize(240f, 20f);
		uIControl.Anchor = UIAnchor.Top | UIAnchor.RightFrac;
		Add(uIControl);
		LThumbCheckbox = new UICheckbox("Invert L Thumb");
		LThumbCheckbox.SetDesignPosition(0f, 5f);
		LThumbCheckbox.Anchor = UIAnchor.Left | UIAnchor.Top;
		LThumbCheckbox.Checked = InputManager.LThumbInvert.GetBool();
		uIControl.Add(LThumbCheckbox);
		RThumbCheckbox = new UICheckbox("Invert R Thumb");
		RThumbCheckbox.SetDesignPosition(120f, 5f);
		RThumbCheckbox.Anchor = UIAnchor.Left | UIAnchor.Top;
		RThumbCheckbox.Checked = InputManager.RThumbInvert.GetBool();
		uIControl.Add(RThumbCheckbox);
	}

	public override void ApplySetting()
	{
		InputManager.MouseInvert.Set(MouseCheckbox.Checked);
		InputManager.LThumbInvert.Set(LThumbCheckbox.Checked);
		InputManager.RThumbInvert.Set(RThumbCheckbox.Checked);
	}

	public override void ResetSetting()
	{
		InputManager.MouseInvert.Reset();
		InputManager.LThumbInvert.Reset();
		InputManager.RThumbInvert.Reset();
		MouseCheckbox.Checked = InputManager.MouseInvert.GetBool();
		LThumbCheckbox.Checked = InputManager.LThumbInvert.GetBool();
		RThumbCheckbox.Checked = InputManager.RThumbInvert.GetBool();
	}
}
