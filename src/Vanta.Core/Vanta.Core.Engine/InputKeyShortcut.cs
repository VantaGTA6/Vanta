using System;

namespace Vanta.Core.Engine;

public class InputKeyShortcut
{
	public string ID;

	public Action Action;

	public InputKeys Key;

	public InputKeys Modifiers;

	public bool AlwaysActive;

	public Setting Setting;

	public string SettingValue
	{
		get
		{
			return $"Key: {Key}; Modifiers: {Modifiers}";
		}
		set
		{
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
					string value2 = array2[1].Trim();
					if (text == "Key")
					{
						Key = Enum.Parse<InputKeys>(value2);
					}
					else if (text == "Modifiers")
					{
						Modifiers = Enum.Parse<InputKeys>(value2);
					}
				}
			}
		}
	}

	public InputKeyShortcut(string id, Action action, InputKeys key, InputKeys modifiers, bool alwaysActive)
	{
		ID = id;
		Action = action;
		Key = key;
		Modifiers = modifiers;
		AlwaysActive = alwaysActive;
		Setting = Settings.Register("InputKey." + id, SettingType.String, SettingValue);
		SettingValue = Setting.GetString();
	}
}
