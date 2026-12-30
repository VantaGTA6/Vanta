using System.Collections.Generic;
using SharpDX.XInput;

namespace Vanta.Core.Engine;

public static class InputBindings
{
	public static Dictionary<string, InputBinding> AllBindings = new Dictionary<string, InputBinding>();

	public static object SyncRoot = new object();

	public static InputBinding Register(string id, string name, string desc, InputMouseButtons mouse, GamepadButtonFlags gamepad, InputMouseAxes mouseax, InputGamepadAxes gamepadax, params InputKeys[] keys)
	{
		lock (SyncRoot)
		{
			if (AllBindings.TryGetValue(id, out var value))
			{
				return value;
			}
			InputBinding inputBinding = new InputBinding(id, name, desc, keys, mouse, gamepad, mouseax, gamepadax);
			AllBindings[id] = inputBinding;
			return inputBinding;
		}
	}

	public static InputBinding Register(string id, string name, string desc, InputMouseButtons mouse, params InputKeys[] keys)
	{
		return Register(id, name, desc, mouse, GamepadButtonFlags.None, InputMouseAxes.None, InputGamepadAxes.None, keys);
	}

	public static InputBinding Register(string id, string name, string desc, InputMouseButtons mouse, GamepadButtonFlags gamepad, params InputKeys[] keys)
	{
		return Register(id, name, desc, mouse, gamepad, InputMouseAxes.None, InputGamepadAxes.None, keys);
	}

	public static InputBinding Register(string id, string name, string desc, GamepadButtonFlags gamepad, params InputKeys[] keys)
	{
		return Register(id, name, desc, InputMouseButtons.None, gamepad, InputMouseAxes.None, InputGamepadAxes.None, keys);
	}

	public static InputBinding Register(string id, string name, string desc, params InputKeys[] keys)
	{
		return Register(id, name, desc, InputMouseButtons.None, GamepadButtonFlags.None, InputMouseAxes.None, InputGamepadAxes.None, keys);
	}

	public static InputBinding Register(string id, string name, string desc, InputMouseAxes mouseax, InputGamepadAxes gamepadax, params InputKeys[] keys)
	{
		return Register(id, name, desc, InputMouseButtons.None, GamepadButtonFlags.None, mouseax, gamepadax, keys);
	}

	public static InputBinding Register(string id, string name, string desc, InputMouseAxes mouseax, GamepadButtonFlags gamepad, params InputKeys[] keys)
	{
		return Register(id, name, desc, InputMouseButtons.None, gamepad, mouseax, InputGamepadAxes.None, keys);
	}

	public static InputBinding Register(string id, string name, string desc, InputGamepadAxes gamepadax, params InputKeys[] keys)
	{
		return Register(id, name, desc, InputMouseButtons.None, GamepadButtonFlags.None, InputMouseAxes.None, gamepadax, keys);
	}

	public static void InitDefault()
	{
		Register("LookUp", "Look Up", "Look Up", InputMouseAxes.NegativeY, InputGamepadAxes.RThumbNegativeY, InputKeys.Up).TimeIntegrate = true;
		Register("LookDown", "Look Down", "Look Down", InputMouseAxes.PositiveY, InputGamepadAxes.RThumbPositiveY, InputKeys.Down).TimeIntegrate = true;
		Register("LookLeft", "Look Left", "Look Left", InputMouseAxes.NegativeX, InputGamepadAxes.RThumbNegativeX, InputKeys.Left).TimeIntegrate = true;
		Register("LookRight", "Look Right", "Look Right", InputMouseAxes.PositiveX, InputGamepadAxes.RThumbPositiveX, InputKeys.Right).TimeIntegrate = true;
		Register("RollLeft", "Roll Left", "Roll Left", InputKeys.Q).TimeIntegrate = true;
		Register("RollRight", "Roll Right", "Roll Right", InputKeys.E).TimeIntegrate = true;
		Register("MoveUp", "Move Up", "Move Up", InputKeys.R);
		Register("MoveDown", "Move Down", "Move Down", InputKeys.F);
		Register("MoveLeft", "Move Left", "Move Left", InputGamepadAxes.LThumbNegativeX, InputKeys.A);
		Register("MoveRight", "Move Right", "Move Right", InputGamepadAxes.LThumbPositiveX, InputKeys.D);
		Register("MoveForward", "Move Forward", "Move Forward", InputGamepadAxes.LThumbNegativeY, InputKeys.W);
		Register("MoveBackward", "Move Backward", "Move Backward", InputGamepadAxes.LThumbPositiveY, InputKeys.S);
		Register("MoveBoost", "Move Boost", "Move Boost", GamepadButtonFlags.A, InputKeys.Shift);
		Register("MoveSlow", "Move Slow", "Move Slow", GamepadButtonFlags.LeftShoulder, InputKeys.Control);
		Register("ZoomIn", "Zoom In", "Zoom in and move slower", InputMouseAxes.WheelUp, GamepadButtonFlags.DPadUp, InputKeys.Z);
		Register("ZoomOut", "Zoom Out", "Zoom out and move faster", InputMouseAxes.WheelDown, GamepadButtonFlags.DPadDown, InputKeys.X);
		Register("Jump", "Jump", "Jump", GamepadButtonFlags.X, InputKeys.Space);
		Register("Aim", "Aim", "Aim", InputMouseButtons.Right, GamepadButtonFlags.LeftShoulder);
		Register("Fire", "Fire", "Fire", InputMouseButtons.Left, GamepadButtonFlags.RightShoulder);
		Register("Fire2", "Fire2", "Fire2", InputMouseButtons.Right);
		Register("Reload", "Reload", "Reload", GamepadButtonFlags.B, InputKeys.R);
		Register("Reload2", "Reload2", "Reload2", InputKeys.F);
		Register("Activate", "Activate", "Activate", GamepadButtonFlags.Y, InputKeys.E);
		Register("Activate2", "Activate2", "Activate2", GamepadButtonFlags.RightShoulder, InputKeys.F);
		Register("Accelerate", "Accelerate", "Accelerate", InputGamepadAxes.RTrigger, InputKeys.W);
		Register("Handbrake", "Handbrake", "Handbrake", GamepadButtonFlags.X, InputKeys.Space);
		Register("Brake", "Brake", "Brake", InputGamepadAxes.LTrigger, InputKeys.S);
		Register("Back", "Back", "Back", InputMouseButtons.None, GamepadButtonFlags.Back, InputMouseAxes.None, InputGamepadAxes.LTrigger, InputKeys.Tab);
		Register("Slot1", "Slot1", "Slot1", GamepadButtonFlags.DPadLeft, InputKeys.D1);
		Register("Slot2", "Slot2", "Slot2", GamepadButtonFlags.B, InputKeys.D2);
		Register("Slot3", "Slot3", "Slot3", GamepadButtonFlags.DPadRight, InputKeys.D3);
		Register("Slot4", "Slot4", "Slot4", GamepadButtonFlags.DPadDown, InputKeys.D4);
		Register("Slot5", "Slot5", "Slot5", InputKeys.D5);
		Register("Slot6", "Slot6", "Slot6", InputKeys.D6);
		Register("Slot7", "Slot7", "Slot7", InputKeys.D7);
		Register("Slot8", "Slot8", "Slot8", InputKeys.D8);
		Register("Slot9", "Slot9", "Slot9", InputKeys.D9);
		Register("Slot10", "Slot10", "Slot10", InputKeys.D0);
		Register("Slot11", "Slot11", "Slot11", InputKeys.OemMinus);
		Register("Slot12", "Slot12", "Slot12", InputKeys.Oemplus);
		Register("Select", "Select", "Select the currently hovered item in the editor", InputMouseButtons.Right, GamepadButtonFlags.LeftShoulder);
		Register("SelectAdd", "SelectAdd", "Hold to add the current item when selecting", InputKeys.Control);
		Register("SelectArea", "SelectArea", "Hold and drag to select the objects inside a rectangle", InputKeys.Shift);
		Register("TimeOfDay", "TimeOfDay", "Hold to change the time of day (editor mode only)", InputMouseButtons.Right);
		Register("ToolModeUp", "Tool Mode Change Up", "Change the current build tool's mode", InputMouseAxes.WheelUp, GamepadButtonFlags.DPadUp);
		Register("ToolModeDown", "Tool Mode Change Down", "Change the current build tool's mode", InputMouseAxes.WheelDown, GamepadButtonFlags.DPadDown);
		Register("ToolRotateLeft", "Tool Rotate Left", "Rotate the current build item left", GamepadButtonFlags.LeftShoulder, InputKeys.Q, InputKeys.NumPad4);
		Register("ToolRotateRight", "Tool Rotate Right", "Rotate the current build item right", GamepadButtonFlags.RightShoulder, InputKeys.E, InputKeys.NumPad6);
		Register("ToolAxisAlign", "Tool Axis Align", "Align build tools to axes", InputKeys.Control);
		Register("ToolSnapBypass", "Tool Snap Bypass", "Bypass snapping for build tools", InputKeys.Shift);
		Register("ToggleConsole", "Toggle Console", "Show or hide the command console", InputKeys.Oemtilde);
		Register("ToggleToolbar", "Toggle Toolbar", "Show or hide the main toolbar", InputKeys.T);
		Register("ToggleStatus", "Toggle Status", "Show or hide the status bar", InputKeys.F1);
		Register("ToggleSelect", "Toggle Select", "Enable or disable object selection", InputKeys.C);
		Register("ToggleSidebar", "Toggle Sidebar", "Show or hide the editor sidebar", InputKeys.N);
		Register("ToggleInfo", "Toggle Info", "Show or hide the information panel", InputKeys.I);
		Register("ToggleView", "Toggle View", "Enable or disable first person view", InputMouseButtons.Middle, GamepadButtonFlags.Start, InputKeys.P);
		Register("ToggleMouse", "Toggle Mouse", "Enable or disable the mouse cursor", InputKeys.Alt);
		Register("ToggleBuild", "Toggle Build", "Enable or disable building tools", InputKeys.B);
		Register("ToggleMenu", "Toggle Menu", "Show or hide the player menu", GamepadButtonFlags.Back, InputKeys.Tab);
		Register("TogglePrefabs", "Toggle Prefabs", "Enable or disable the prefabs system", GamepadButtonFlags.None, InputKeys.G);
		Register("ToggleJetpack", "Toggle Jetpack", "Enable or disable player's jetpack", InputKeys.J);
		Register("ToggleLight", "Toggle Light", "Enable or disable player's light", GamepadButtonFlags.DPadRight, InputKeys.L);
		Register("ToggleChat", "Toggle Chat", "Show or hide the chat box", InputKeys.Return);
		Register("ToggleUI", "Toggle UI", "Enable or disable player user interface", InputKeys.U);
		Register("UIClick", "UI Click", "Click", InputMouseButtons.Left).BypassMouseDisable = true;
		Register("UICancel", "UI Cancel", "Cancel", GamepadButtonFlags.B, InputKeys.Back).BypassMouseDisable = true;
		Register("UIActivate", "UI Activate", "Activate", GamepadButtonFlags.A, InputKeys.Return).BypassMouseDisable = true;
		Register("UISecondary", "UI Secondary", "Secondary", InputMouseButtons.Right, GamepadButtonFlags.X).BypassMouseDisable = true;
		Register("UIScrollUp", "UI Scroll Up", "Scroll Up", InputKeys.Prior).BypassMouseDisable = true;
		Register("UIScrollDown", "UI Scroll Down", "Scroll Down", InputKeys.Next).BypassMouseDisable = true;
		Register("UILeft", "UI Left", "Left", GamepadButtonFlags.DPadLeft, InputKeys.Left).BypassMouseDisable = true;
		Register("UIRight", "UI Right", "Right", GamepadButtonFlags.DPadRight, InputKeys.Right).BypassMouseDisable = true;
		Register("UIDown", "UI Down", "Down", GamepadButtonFlags.DPadDown, InputKeys.Down).BypassMouseDisable = true;
		Register("UIUp", "UI Up", "Up", GamepadButtonFlags.DPadUp, InputKeys.Up).BypassMouseDisable = true;
	}
}
