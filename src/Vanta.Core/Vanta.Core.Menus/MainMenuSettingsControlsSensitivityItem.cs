using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuSettingsControlsSensitivityItem : MainMenuSettingsItem
{
	public UINumEdit MouseXYNumEdit;

	public UINumEdit MouseWheelNumEdit;

	public UINumEdit GamepadLNumEdit;

	public UINumEdit GamepadRNumEdit;

	public UIText MouseXYLabel;

	public UIText MouseWheelLabel;

	public UIText GamepadLLabel;

	public UIText GamepadRLabel;

	public MainMenuSettingsControlsSensitivityItem(MainMenuSettingsList list)
		: base(list)
	{
		AddTitle("Sensitivity");
		float controlX = ControlX;
		MouseXYLabel = new UIText("XY");
		MouseXYLabel.SetDesignSize(40f, 20f);
		MouseXYLabel.SetDesignPosition(controlX, 5f);
		MouseXYLabel.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		MouseXYLabel.TextAlign = UITextAlign.Right;
		MouseXYLabel.TextRightPadding = new Vector2(5f, 0f);
		Add(MouseXYLabel);
		MouseXYNumEdit = new UINumEdit(buttonsVisible: false);
		MouseXYNumEdit.SetDesignSize(80f, 20f);
		MouseXYNumEdit.SetDesignPosition(controlX + 40f, 4f);
		MouseXYNumEdit.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		MouseXYNumEdit.SetValue(InputManager.MouseSensitivity.GetFloat() * 1000f);
		Add(MouseXYNumEdit);
		controlX += 180f;
		MouseWheelLabel = new UIText("Wheel");
		MouseWheelLabel.SetDesignSize(80f, 20f);
		MouseWheelLabel.SetDesignPosition(controlX, 5f);
		MouseWheelLabel.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		MouseWheelLabel.TextAlign = UITextAlign.Right;
		MouseWheelLabel.TextRightPadding = new Vector2(5f, 0f);
		Add(MouseWheelLabel);
		MouseWheelNumEdit = new UINumEdit(buttonsVisible: false);
		MouseWheelNumEdit.SetDesignSize(80f, 20f);
		MouseWheelNumEdit.SetDesignPosition(controlX + 80f, 4f);
		MouseWheelNumEdit.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		MouseWheelNumEdit.SetValue(InputManager.MouseWheelSensitivity.GetFloat() * 10f);
		Add(MouseWheelNumEdit);
		controlX = list.DesignSize.X * 0.7f - list.RightPadding;
		GamepadLLabel = new UIText("L");
		GamepadLLabel.SetDesignSize(40f, 20f);
		GamepadLLabel.SetDesignPosition(controlX, 5f);
		GamepadLLabel.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		GamepadLLabel.TextAlign = UITextAlign.Right;
		GamepadLLabel.TextRightPadding = new Vector2(5f, 0f);
		Add(GamepadLLabel);
		GamepadLNumEdit = new UINumEdit(buttonsVisible: false);
		GamepadLNumEdit.SetDesignSize(80f, 20f);
		GamepadLNumEdit.SetDesignPosition(controlX + 40f, 4f);
		GamepadLNumEdit.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		GamepadLNumEdit.SetValue(InputManager.LThumbSensitivity.GetFloat());
		Add(GamepadLNumEdit);
		controlX += 150f;
		GamepadRLabel = new UIText("R");
		GamepadRLabel.SetDesignSize(80f, 20f);
		GamepadRLabel.SetDesignPosition(controlX, 5f);
		GamepadRLabel.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		GamepadRLabel.TextAlign = UITextAlign.Right;
		GamepadRLabel.TextRightPadding = new Vector2(5f, 0f);
		Add(GamepadRLabel);
		GamepadRNumEdit = new UINumEdit(buttonsVisible: false);
		GamepadRNumEdit.SetDesignSize(80f, 20f);
		GamepadRNumEdit.SetDesignPosition(controlX + 80f, 4f);
		GamepadRNumEdit.Anchor = UIAnchor.Top | UIAnchor.LeftFrac | UIAnchor.RightFrac;
		GamepadRNumEdit.SetValue(InputManager.RThumbSensitivity.GetFloat());
		Add(GamepadRNumEdit);
	}

	public override void ApplySetting()
	{
		InputManager.MouseSensitivity.Set((float)(MouseXYNumEdit.Value * 0.001m));
		InputManager.MouseWheelSensitivity.Set((float)(MouseWheelNumEdit.Value * 0.1m));
		InputManager.LThumbSensitivity.Set((float)GamepadLNumEdit.Value);
		InputManager.RThumbSensitivity.Set((float)GamepadRNumEdit.Value);
	}

	public override void ResetSetting()
	{
		InputManager.MouseSensitivity.Reset();
		InputManager.MouseWheelSensitivity.Reset();
		InputManager.LThumbSensitivity.Reset();
		InputManager.RThumbSensitivity.Reset();
		MouseXYNumEdit.SetValue(InputManager.MouseSensitivity.GetFloat() * 1000f);
		MouseWheelNumEdit.SetValue(InputManager.MouseWheelSensitivity.GetFloat() * 10f);
		GamepadLNumEdit.SetValue(InputManager.LThumbSensitivity.GetFloat());
		GamepadRNumEdit.SetValue(InputManager.RThumbSensitivity.GetFloat());
	}
}
