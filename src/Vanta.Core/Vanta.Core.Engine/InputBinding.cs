using System;
using System.Collections.Generic;
using System.Text;
using SharpDX.XInput;

namespace Vanta.Core.Engine;

public class InputBinding
{
	public string ID;

	public string Name;

	public string Description;

	public InputKeys[] Keys;

	public InputMouseAxes MouseAxes;

	public InputMouseButtons MouseButtons;

	public GamepadButtonFlags GamepadButtons;

	public InputGamepadAxes GamepadAxes;

	public Setting Setting;

	public bool TimeIntegrate;

	public bool BypassMouseDisable;

	public static string[] KeysOptions;

	public static string[] MouseAxesOptions;

	public static string[] MouseButtonsOptions;

	public static string[] GamepadAxesOptions;

	public static string[] GamepadButtonsOptions;

	public string SettingValue
	{
		get
		{
			StringBuilder stringBuilder = new StringBuilder();
			if (Keys != null)
			{
				stringBuilder.Append("Keys: ");
				for (int i = 0; i < Keys.Length; i++)
				{
					if (i != 0)
					{
						stringBuilder.Append(" ");
					}
					stringBuilder.Append(Keys[i].ToString());
				}
			}
			if (MouseAxes != InputMouseAxes.None)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append("; ");
				}
				stringBuilder.Append("MouseAxes: ");
				stringBuilder.Append(MouseAxes.ToString());
			}
			if (MouseButtons != InputMouseButtons.None)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append("; ");
				}
				stringBuilder.Append("Mouse: ");
				stringBuilder.Append(MouseButtons.ToString());
			}
			if (GamepadButtons != GamepadButtonFlags.None)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append("; ");
				}
				stringBuilder.Append("Gamepad: ");
				stringBuilder.Append(GamepadButtons.ToString());
			}
			if (GamepadAxes != InputGamepadAxes.None)
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append("; ");
				}
				stringBuilder.Append("GamepadAxes: ");
				stringBuilder.Append(GamepadAxes.ToString());
			}
			return stringBuilder.ToString();
		}
		set
		{
			Keys = null;
			MouseButtons = InputMouseButtons.None;
			GamepadButtons = GamepadButtonFlags.None;
			if (string.IsNullOrEmpty(value))
			{
				return;
			}
			string[] array = value.Split(';');
			for (int i = 0; i < array.Length; i++)
			{
				string[] array2 = array[i].Trim().Split(':');
				if (array2.Length == 2)
				{
					string text = array2[0].Trim();
					string text2 = array2[1].Trim();
					switch (text)
					{
					case "Keys":
						Keys = GetKeysValue(text2);
						break;
					case "MouseAxes":
						MouseAxes = Enum.Parse<InputMouseAxes>(text2);
						break;
					case "Mouse":
						MouseButtons = Enum.Parse<InputMouseButtons>(text2);
						break;
					case "Gamepad":
						GamepadButtons = Enum.Parse<GamepadButtonFlags>(text2);
						break;
					case "GamepadAxes":
						GamepadAxes = Enum.Parse<InputGamepadAxes>(text2);
						break;
					}
				}
			}
		}
	}

	public static string GetHintString(string id, bool forGamepad)
	{
		InputBinding value;
		lock (InputBindings.SyncRoot)
		{
			InputBindings.AllBindings.TryGetValue(id, out value);
		}
		if (value == null)
		{
			string[] array = id?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (array != null && array.Length > 1)
			{
				for (int i = 0; i < array.Length; i++)
				{
					array[i] = GetHintString(array[i], forGamepad);
				}
				return string.Join(", ", array);
			}
			return string.Empty;
		}
		if (forGamepad)
		{
			if (value.GamepadAxes != InputGamepadAxes.None)
			{
				return GetGamepadAxesString(value.GamepadAxes);
			}
			if (value.GamepadButtons != GamepadButtonFlags.None)
			{
				return GetGamepadButtonsString(value.GamepadButtons);
			}
		}
		if (value.Keys != null && value.Keys.Length != 0)
		{
			return GetKeyString(value.Keys[0]);
		}
		if (value.MouseAxes != InputMouseAxes.None)
		{
			return GetMouseAxesString(value.MouseAxes);
		}
		if (value.MouseButtons != InputMouseButtons.None)
		{
			return GetMouseButtonsString(value.MouseButtons);
		}
		return string.Empty;
	}

	public static string GetKeyString(InputKeys key)
	{
		return key.ToString();
	}

	public static string GetKeysString(params InputKeys[] keys)
	{
		if (keys == null)
		{
			return string.Empty;
		}
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < keys.Length; i++)
		{
			if (i != 0)
			{
				stringBuilder.Append(" ");
			}
			stringBuilder.Append(keys[i].ToString());
		}
		return stringBuilder.ToString();
	}

	public static string GetMouseAxesString(InputMouseAxes ma)
	{
		return ma switch
		{
			InputMouseAxes.None => "None", 
			InputMouseAxes.NegativeX => "-X", 
			InputMouseAxes.PositiveX => "+X", 
			InputMouseAxes.NegativeY => "-Y", 
			InputMouseAxes.PositiveY => "+Y", 
			InputMouseAxes.WheelUp => "Wheel Up", 
			InputMouseAxes.WheelDown => "Wheel Down", 
			_ => ma.ToString(), 
		};
	}

	public static string GetMouseButtonsString(InputMouseButtons mb)
	{
		return mb switch
		{
			InputMouseButtons.None => "None", 
			InputMouseButtons.Left => "Left Button", 
			InputMouseButtons.Right => "Right Button", 
			InputMouseButtons.Middle => "Middle Button", 
			InputMouseButtons.XButton1 => "XButton 1", 
			InputMouseButtons.XButton2 => "XButton 2", 
			_ => mb.ToString(), 
		};
	}

	public static string GetGamepadAxesString(InputGamepadAxes ga)
	{
		return ga switch
		{
			InputGamepadAxes.None => "None", 
			InputGamepadAxes.LThumbNegativeX => "L Thumb -X", 
			InputGamepadAxes.LThumbPositiveX => "L Thumb +X", 
			InputGamepadAxes.LThumbNegativeY => "L Thumb -Y", 
			InputGamepadAxes.LThumbPositiveY => "L Thumb +Y", 
			InputGamepadAxes.RThumbNegativeX => "R Thumb -X", 
			InputGamepadAxes.RThumbPositiveX => "R Thumb +X", 
			InputGamepadAxes.RThumbNegativeY => "R Thumb -Y", 
			InputGamepadAxes.RThumbPositiveY => "R Thumb +Y", 
			InputGamepadAxes.LTrigger => "L Trigger", 
			InputGamepadAxes.RTrigger => "R Trigger", 
			_ => ga.ToString(), 
		};
	}

	public static string GetGamepadButtonsString(GamepadButtonFlags gb)
	{
		return gb switch
		{
			GamepadButtonFlags.None => "None", 
			GamepadButtonFlags.DPadUp => "D-Pad Up", 
			GamepadButtonFlags.DPadDown => "D-Pad Down", 
			GamepadButtonFlags.DPadLeft => "D-Pad Left", 
			GamepadButtonFlags.DPadRight => "D-Pad Right", 
			GamepadButtonFlags.LeftThumb => "Left Thumb", 
			GamepadButtonFlags.RightThumb => "Right Thumb", 
			GamepadButtonFlags.LeftShoulder => "Left Shoulder", 
			GamepadButtonFlags.RightShoulder => "Right Shoulder", 
			_ => gb.ToString(), 
		};
	}

	public static InputKeys[] GetKeysValue(string str)
	{
		string[] array = str.Split(' ');
		List<InputKeys> list = new List<InputKeys>();
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string value = array2[i].Trim();
			if (!string.IsNullOrEmpty(value) && Enum.TryParse<InputKeys>(value, ignoreCase: true, out var result))
			{
				list.Add(result);
			}
		}
		return list.ToArray();
	}

	public static InputMouseAxes GetMouseAxesValue(string ma)
	{
		return ma switch
		{
			"None" => InputMouseAxes.None, 
			"-X" => InputMouseAxes.NegativeX, 
			"+X" => InputMouseAxes.PositiveX, 
			"-Y" => InputMouseAxes.NegativeY, 
			"+Y" => InputMouseAxes.PositiveY, 
			"Wheel Up" => InputMouseAxes.WheelUp, 
			"Wheel Down" => InputMouseAxes.WheelDown, 
			_ => Enum.Parse<InputMouseAxes>(ma), 
		};
	}

	public static InputMouseButtons GetMouseButtonsValue(string mb)
	{
		return mb switch
		{
			"None" => InputMouseButtons.None, 
			"Left Button" => InputMouseButtons.Left, 
			"Right Button" => InputMouseButtons.Right, 
			"Middle Button" => InputMouseButtons.Middle, 
			"XButton 1" => InputMouseButtons.XButton1, 
			"XButton 2" => InputMouseButtons.XButton2, 
			_ => Enum.Parse<InputMouseButtons>(mb), 
		};
	}

	public static InputGamepadAxes GetGamepadAxesValue(string ga)
	{
		return ga switch
		{
			"None" => InputGamepadAxes.None, 
			"L Thumb -X" => InputGamepadAxes.LThumbNegativeX, 
			"L Thumb +X" => InputGamepadAxes.LThumbPositiveX, 
			"L Thumb -Y" => InputGamepadAxes.LThumbNegativeY, 
			"L Thumb +Y" => InputGamepadAxes.LThumbPositiveY, 
			"R Thumb -X" => InputGamepadAxes.RThumbNegativeX, 
			"R Thumb +X" => InputGamepadAxes.RThumbPositiveX, 
			"R Thumb -Y" => InputGamepadAxes.RThumbNegativeY, 
			"R Thumb +Y" => InputGamepadAxes.RThumbPositiveY, 
			"L Trigger" => InputGamepadAxes.LTrigger, 
			"R Trigger" => InputGamepadAxes.RTrigger, 
			_ => Enum.Parse<InputGamepadAxes>(ga), 
		};
	}

	public static GamepadButtonFlags GetGamepadButtonsValue(string gb)
	{
		return gb switch
		{
			"None" => GamepadButtonFlags.None, 
			"D-Pad Up" => GamepadButtonFlags.DPadUp, 
			"D-Pad Down" => GamepadButtonFlags.DPadDown, 
			"D-Pad Left" => GamepadButtonFlags.DPadLeft, 
			"D-Pad Right" => GamepadButtonFlags.DPadRight, 
			"Left Thumb" => GamepadButtonFlags.LeftThumb, 
			"Right Thumb" => GamepadButtonFlags.RightThumb, 
			"Left Shoulder" => GamepadButtonFlags.LeftShoulder, 
			"Right Shoulder" => GamepadButtonFlags.RightShoulder, 
			_ => Enum.Parse<GamepadButtonFlags>(gb), 
		};
	}

	static InputBinding()
	{
		MouseAxesOptions = new string[7] { "None", "-X", "+X", "-Y", "+Y", "Wheel Up", "Wheel Down" };
		MouseButtonsOptions = new string[6] { "None", "Left Button", "Right Button", "Middle Button", "XButton 1", "XButton 2" };
		GamepadAxesOptions = new string[11]
		{
			"None", "L Thumb -X", "L Thumb +X", "L Thumb -Y", "L Thumb +Y", "R Thumb -X", "R Thumb +X", "R Thumb -Y", "R Thumb +Y", "L Trigger",
			"R Trigger"
		};
		GamepadButtonsOptions = new string[15]
		{
			"None", "A", "B", "X", "Y", "Start", "Back", "D-Pad Up", "D-Pad Down", "D-Pad Left",
			"D-Pad Right", "Left Thumb", "Right Thumb", "Left Shoulder", "Right Shoulder"
		};
		InputKeys[] values = Enum.GetValues<InputKeys>();
		KeysOptions = new string[values.Length + 1];
		KeysOptions[0] = "";
		for (int i = 0; i < values.Length; i++)
		{
			KeysOptions[i + 1] = values[i].ToString();
		}
	}

	public InputBinding(string id, string name, string desc, InputKeys[] defaultkeys, InputMouseButtons defaultmouse, GamepadButtonFlags defaultgamepad, InputMouseAxes defaultmouseax, InputGamepadAxes defaultgamepadax)
	{
		ID = id;
		Name = name;
		Description = desc;
		Keys = defaultkeys;
		MouseAxes = defaultmouseax;
		MouseButtons = defaultmouse;
		GamepadButtons = defaultgamepad;
		GamepadAxes = defaultgamepadax;
		Setting = Settings.Register("Input." + id, SettingType.String, SettingValue);
		SettingValue = Setting.GetString();
	}

	public void UpdateSetting()
	{
		Setting.Set(SettingValue);
	}

	public void ResetToDefault()
	{
		Setting.Reset();
		SettingValue = Setting.GetString();
	}

	public override string ToString()
	{
		return base.ToString();
	}
}
