using System;
using System.Collections.Generic;
using System.Text;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public static class Settings
{
	public static string FileName;

	public static Dictionary<string, Setting> AllSettings;

	public static Dictionary<string, Setting> LoadedValues;

	public static object SyncRoot;

	public static bool Loaded;

	static Settings()
	{
		FileName = "Vanta.Settings.ini";
		AllSettings = new Dictionary<string, Setting>();
		LoadedValues = new Dictionary<string, Setting>();
		SyncRoot = new object();
		Loaded = false;
		Commands.Register("SaveSettings", "", (Func<string>)Save, (Game)null);
		Commands.Register("LoadSettings", "", (Func<string>)Load, (Game)null);
		Commands.Register("Settings", "", (Func<string>)GetAllSettings, (Game)null);
		Commands.Register("Settings.Reset", "", (Func<string>)ResetSettings, (Game)null);
	}

	public static Setting Register(string name, SettingType type, object defaultValue, bool requireRestart = false, bool debugOnly = false)
	{
		return Register(name, type, defaultValue, null, requireRestart, debugOnly);
	}

	public static Setting Register(string name, SettingType type, object defaultValue, string info, bool requireRestart = false, bool debugOnly = false, string[] options = null)
	{
		string key = name.ToLowerInvariant();
		lock (SyncRoot)
		{
			if (AllSettings.TryGetValue(key, out var value))
			{
				return value;
			}
			Setting setting = new Setting(name, type, defaultValue, requireRestart, debugOnly, info, options);
			AllSettings[key] = setting;
			if (LoadedValues.TryGetValue(key, out var value2))
			{
				setting.Parse(value2.GetString());
			}
			return setting;
		}
	}

	/// <summary>Overrides a setting for this process (benchmarks, A/B runs). Applies to settings registered
	/// later as well. Not persisted unless something calls <see cref="Save"/>.</summary>
	public static bool Override(string name, string value)
	{
		string key = name.ToLowerInvariant();
		lock (SyncRoot)
		{
			LoadedValues[key] = new Setting(name, value);
			return !AllSettings.TryGetValue(key, out var setting) || setting.Parse(value);
		}
	}

	/// <summary>Current values of the registered settings whose names start with one of the prefixes.</summary>
	public static SortedDictionary<string, string> Snapshot(string[] prefixes)
	{
		var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
		lock (SyncRoot)
		{
			foreach (var setting in AllSettings.Values)
			{
				if (Array.Exists(prefixes, p => setting.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
					result[setting.Name] = setting.ToString();
			}
		}
		return result;
	}

	/// <summary>When set (benchmark runs), <see cref="Save"/> does nothing so temporary overrides never reach the ini.</summary>
	public static bool SaveDisabled;

	public static string Save()
	{
		if (SaveDisabled)
		{
			return "Saving settings is disabled for this run.";
		}
		StringBuilder stringBuilder = new StringBuilder();
		lock (SyncRoot)
		{
			List<string> list = new List<string>();
			foreach (KeyValuePair<string, Setting> allSetting in AllSettings)
			{
				Setting value = allSetting.Value;
				if (!value.DebugOnly)
				{
					list.Add($"{value.Name} {value}\r\n");
				}
			}
			foreach (KeyValuePair<string, Setting> loadedValue in LoadedValues)
			{
				if (!AllSettings.ContainsKey(loadedValue.Key))
				{
					list.Add(loadedValue.Value.Name + " " + loadedValue.Value.GetString() + "\r\n");
				}
			}
			list.Sort();
			foreach (string item in list)
			{
				stringBuilder.Append(item);
			}
		}
		string text = stringBuilder.ToString();
		StartupUtil.SaveString(FileName, text);
		return "Saved " + FileName;
	}

	public static string Load()
	{
		if (Loaded)
		{
			return "Settings loaded.";
		}
		string text = StartupUtil.LoadString(FileName);
		if (string.IsNullOrEmpty(text))
		{
			return "Using default settings.";
		}
		char[] separator = new char[1] { '\n' };
		_ = new char[2] { '\t', ' ' };
		string[] array = text.Split(separator, StringSplitOptions.RemoveEmptyEntries);
		lock (SyncRoot)
		{
			string[] array2 = array;
			foreach (string text2 in array2)
			{
				if (!string.IsNullOrEmpty(text2))
				{
					int num = text2.IndexOf(" ");
					if (num > 0 && num < text2.Length)
					{
						string text3 = text2.Substring(0, num);
						string text4 = text2.Substring(num + 1).Trim();
						Setting.Set(text3, text4);
						LoadedValues[text3.ToLowerInvariant()] = new Setting(text3, text4);
					}
				}
			}
		}
		Loaded = true;
		return "Loaded " + FileName;
	}

	public static bool ConsoleTrySetOrGet(VantaCore core, string name, string[] args, bool tryset)
	{
		if (AllSettings.TryGetValue(name?.ToLowerInvariant(), out var value))
		{
			if (tryset && !value.Parse(string.Join(",", args)))
			{
				Console.Write(core, value.Name, "Error: Unable to parse input of type " + value.Type);
			}
			Console.Write(core, value.Name, value.ToString());
			if (tryset && value.RequireRestart)
			{
				Console.Write(core, value.Name, "Requires restart for changes to take effect.");
			}
			return true;
		}
		return false;
	}

	public static bool TrySetSetting(string name, string[] args)
	{
		if (AllSettings.TryGetValue(name?.ToLowerInvariant(), out var value))
		{
			return value.Parse(string.Join(",", args));
		}
		return false;
	}

	public static string TryGetSetting(string name)
	{
		if (AllSettings.TryGetValue(name?.ToLowerInvariant(), out var value))
		{
			return value.ToString();
		}
		return null;
	}

	private static string GetAllSettings()
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (KeyValuePair<string, Setting> allSetting in AllSettings)
		{
			stringBuilder.AppendLine();
			stringBuilder.AppendFormat(" {0} : {1}", allSetting.Value.Name, allSetting.Value.ToString());
		}
		return stringBuilder.ToString();
	}

	private static string ResetSettings()
	{
		foreach (KeyValuePair<string, Setting> allSetting in AllSettings)
		{
			allSetting.Value.Reset();
		}
		return "All settings reset to default values. Restart for all changes to take effect.";
	}
}
