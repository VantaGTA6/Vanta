using Vanta.Core.Engine;
using Vanta.Core.UI;
using SharpDX.XInput;

namespace Vanta.Core.Menus;

public class MainMenuSettingsControlsItem : MainMenuSettingsItem
{
	public InputBinding Binding;

	public InputMouseAxes MouseAxes;

	public InputMouseButtons MouseButtons;

	public InputKeys[] Keys;

	public InputGamepadAxes GamepadAxes;

	public GamepadButtonFlags GamepadButtons;

	public UIButton MouseButton;

	public UIButton KeysButton;

	public UIButton GamepadButton;

	public MainMenuSettingsControlsItem(MainMenuSettingsList list, InputBinding binding)
		: base(list)
	{
		Binding = binding;
		MouseAxes = binding.MouseAxes;
		MouseButtons = binding.MouseButtons;
		Keys = binding.Keys;
		GamepadAxes = binding.GamepadAxes;
		GamepadButtons = binding.GamepadButtons;
		AddTitle(binding.Name);
		float controlX = ControlX;
		MouseButton = new UIButton(GetMouseButtonText(MouseAxes, MouseButtons));
		MouseButton.SetDesignSize(100f, 24f);
		MouseButton.SetDesignPosition(controlX, 3f);
		MouseButton.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		MouseButton.OnClick += MouseButton_OnClick;
		Add(MouseButton);
		controlX = list.DesignSize.X * 0.5f - list.RightPadding;
		KeysButton = new UIButton(GetKeysButtonText(Keys));
		KeysButton.SetDesignSize(100f, 24f);
		KeysButton.SetDesignPosition(controlX, 3f);
		KeysButton.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		KeysButton.OnClick += KeyboardButton_OnClick;
		Add(KeysButton);
		controlX = list.DesignSize.X * 0.75f - list.RightPadding;
		GamepadButton = new UIButton(GetGamepadButtonText(GamepadAxes, GamepadButtons));
		GamepadButton.SetDesignSize(100f, 24f);
		GamepadButton.SetDesignPosition(controlX, 3f);
		GamepadButton.Anchor = UIAnchor.Top | UIAnchor.LeftFrac;
		GamepadButton.OnClick += GamepadButton_OnClick;
		Add(GamepadButton);
	}

	private void MouseButton_OnClick(UIControl control, int button)
	{
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(300f, 115f);
		UIText uIText = new UIText("Binding: " + Binding.Name, autosize: true);
		uIText.SetDesignPosition(20f, 5f);
		uIControl.Add(uIText);
		UIText uIText2 = new UIText("Mouse Axis:", autosize: true);
		uIText2.SetDesignPosition(20f, 35f);
		uIControl.Add(uIText2);
		UIDropdown axisDropdown = new UIDropdown();
		axisDropdown.SetDesignSize(140f, 20f);
		axisDropdown.SetDesignPosition(130f, 34f);
		UIDropdown uIDropdown = axisDropdown;
		object[] mouseAxesOptions = InputBinding.MouseAxesOptions;
		uIDropdown.AddItems(mouseAxesOptions);
		axisDropdown.SelectItem(InputBinding.GetMouseAxesString(MouseAxes));
		uIControl.Add(axisDropdown);
		UIText uIText3 = new UIText("Mouse Button:", autosize: true);
		uIText3.SetDesignPosition(20f, 70f);
		uIControl.Add(uIText3);
		UIDropdown buttonDropdown = new UIDropdown();
		buttonDropdown.SetDesignSize(140f, 20f);
		buttonDropdown.SetDesignPosition(130f, 69f);
		UIDropdown uIDropdown2 = buttonDropdown;
		mouseAxesOptions = InputBinding.MouseButtonsOptions;
		uIDropdown2.AddItems(mouseAxesOptions);
		buttonDropdown.SelectItem(InputBinding.GetMouseButtonsString(MouseButtons));
		uIControl.Add(buttonDropdown);
		UIDialog.Show(Canvas, "Edit Mouse Binding: " + Binding.Name, uIControl, UIDialogButtons.OkCancel, (UIDialog d) =>
		{
			if (d.Result == UIDialogResult.Ok)
			{
				MouseAxes = InputBinding.GetMouseAxesValue(axisDropdown.SelectedText);
				MouseButtons = InputBinding.GetMouseButtonsValue(buttonDropdown.SelectedText);
				MouseButton.SetText(GetMouseButtonText(MouseAxes, MouseButtons));
			}
			MouseButton.Focus();
		});
	}

	private void KeyboardButton_OnClick(UIControl control, int button)
	{
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(300f, 145f);
		UIText uIText = new UIText("Binding: " + Binding.Name, autosize: true);
		uIText.SetDesignPosition(20f, 5f);
		uIControl.Add(uIText);
		UIText uIText2 = new UIText("Key(s):", autosize: true);
		uIText2.SetDesignPosition(20f, 35f);
		uIControl.Add(uIText2);
		UIDropdown keysDropdown = new UIDropdown(typable: true);
		keysDropdown.SetDesignSize(150f, 20f);
		keysDropdown.SetDesignPosition(120f, 34f);
		UIDropdown uIDropdown = keysDropdown;
		object[] keysOptions = InputBinding.KeysOptions;
		uIDropdown.AddItems(keysOptions);
		keysDropdown.SelectItem(InputBinding.GetKeysString(Keys));
		uIControl.Add(keysDropdown);
		UIText uIText3 = new UIText("Select a key to bind from the drop down list, or type in the box. Multiple bindings can be separated by a space.");
		uIText3.TextWrap = true;
		uIText3.SetDesignSize(260f, 60f);
		uIText3.SetDesignPosition(20f, 70f);
		uIControl.Add(uIText3);
		UIDialog.Show(Canvas, "Edit Keyboard Binding: " + Binding.Name, uIControl, UIDialogButtons.OkCancel, (UIDialog d) =>
		{
			if (d.Result == UIDialogResult.Ok)
			{
				Keys = InputBinding.GetKeysValue(keysDropdown.SelectedText);
				KeysButton.SetText(GetKeysButtonText(Keys));
			}
			KeysButton.Focus();
		});
	}

	private void GamepadButton_OnClick(UIControl control, int button)
	{
		UIControl uIControl = new UIControl();
		uIControl.SetDesignSize(300f, 115f);
		UIText uIText = new UIText("Binding: " + Binding.Name, autosize: true);
		uIText.SetDesignPosition(20f, 5f);
		uIControl.Add(uIText);
		UIText uIText2 = new UIText("Gamepad Axis:", autosize: true);
		uIText2.SetDesignPosition(20f, 35f);
		uIControl.Add(uIText2);
		UIDropdown axisDropdown = new UIDropdown();
		axisDropdown.SetDesignSize(140f, 20f);
		axisDropdown.SetDesignPosition(130f, 34f);
		UIDropdown uIDropdown = axisDropdown;
		object[] gamepadAxesOptions = InputBinding.GamepadAxesOptions;
		uIDropdown.AddItems(gamepadAxesOptions);
		axisDropdown.SelectItem(InputBinding.GetGamepadAxesString(GamepadAxes));
		uIControl.Add(axisDropdown);
		UIText uIText3 = new UIText("Gamepad Button:", autosize: true);
		uIText3.SetDesignPosition(20f, 70f);
		uIControl.Add(uIText3);
		UIDropdown buttonDropdown = new UIDropdown();
		buttonDropdown.SetDesignSize(140f, 20f);
		buttonDropdown.SetDesignPosition(130f, 69f);
		UIDropdown uIDropdown2 = buttonDropdown;
		gamepadAxesOptions = InputBinding.GamepadButtonsOptions;
		uIDropdown2.AddItems(gamepadAxesOptions);
		buttonDropdown.SelectItem(InputBinding.GetGamepadButtonsString(GamepadButtons));
		uIControl.Add(buttonDropdown);
		UIDialog.Show(Canvas, "Edit Gamepad Binding: " + Binding.Name, uIControl, UIDialogButtons.OkCancel, (UIDialog d) =>
		{
			if (d.Result == UIDialogResult.Ok)
			{
				GamepadAxes = InputBinding.GetGamepadAxesValue(axisDropdown.SelectedText);
				GamepadButtons = InputBinding.GetGamepadButtonsValue(buttonDropdown.SelectedText);
				GamepadButton.SetText(GetGamepadButtonText(GamepadAxes, GamepadButtons));
			}
			GamepadButton.Focus();
		});
	}

	public override void ApplySetting()
	{
		Binding.MouseAxes = MouseAxes;
		Binding.MouseButtons = MouseButtons;
		Binding.Keys = Keys;
		Binding.GamepadAxes = GamepadAxes;
		Binding.GamepadButtons = GamepadButtons;
		Binding.UpdateSetting();
	}

	public override void ResetSetting()
	{
		Binding.ResetToDefault();
		MouseAxes = Binding.MouseAxes;
		MouseButtons = Binding.MouseButtons;
		Keys = Binding.Keys;
		GamepadAxes = Binding.GamepadAxes;
		GamepadButtons = Binding.GamepadButtons;
		MouseButton.SetText(GetMouseButtonText(MouseAxes, MouseButtons));
		KeysButton.SetText(GetKeysButtonText(Keys));
		GamepadButton.SetText(GetGamepadButtonText(GamepadAxes, GamepadButtons));
	}

	private string GetMouseButtonText(InputMouseAxes ma, InputMouseButtons mb)
	{
		string result = "";
		if (ma != InputMouseAxes.None)
		{
			result = InputBinding.GetMouseAxesString(ma);
		}
		if (mb != InputMouseButtons.None)
		{
			result = InputBinding.GetMouseButtonsString(mb);
		}
		return result;
	}

	private string GetKeysButtonText(InputKeys[] keys)
	{
		return InputBinding.GetKeysString(keys);
	}

	private string GetGamepadButtonText(InputGamepadAxes ga, GamepadButtonFlags gb)
	{
		string result = "";
		if (ga != InputGamepadAxes.None)
		{
			result = InputBinding.GetGamepadAxesString(ga);
		}
		if (gb != GamepadButtonFlags.None)
		{
			result = InputBinding.GetGamepadButtonsString(gb);
		}
		return result;
	}
}
