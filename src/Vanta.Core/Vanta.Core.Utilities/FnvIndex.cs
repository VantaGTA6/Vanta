using System.Collections.Generic;

namespace Vanta.Core.Utilities;

public static class FnvIndex
{
	public static Dictionary<string, Dictionary<ulong, string>> Index = new Dictionary<string, Dictionary<ulong, string>>();

	private static object SyncRoot = new object();

	public static Dictionary<ulong, string> EnsureIndex(string category)
	{
		lock (SyncRoot)
		{
			if (!Index.TryGetValue(category, out var value))
			{
				value = new Dictionary<ulong, string>();
				Index[category] = value;
			}
			return value;
		}
	}

	public static bool Ensure(string str, string category = "")
	{
		Dictionary<ulong, string> dictionary = EnsureIndex(category);
		ulong num = FnvHash.GenHash(str);
		if (num == 0L)
		{
			return true;
		}
		lock (SyncRoot)
		{
			if (!dictionary.ContainsKey(num))
			{
				dictionary.Add(num, str);
				return false;
			}
		}
		return true;
	}

	public static string TryGetString(ulong hash, string category = "")
	{
		lock (SyncRoot)
		{
			Dictionary<ulong, string> value2;
			string value3;
			if (string.IsNullOrEmpty(category))
			{
				foreach (KeyValuePair<string, Dictionary<ulong, string>> item in Index)
				{
					if (item.Value.TryGetValue(hash, out var value))
					{
						return value;
					}
				}
			}
			else if (Index.TryGetValue(category, out value2) && value2.TryGetValue(hash, out value3))
			{
				return value3;
			}
		}
		return string.Empty;
	}

	public static void LoadStringsFile(string game)
	{
		string[] array = StartupUtil.LoadLines("Vanta.Games." + game + ".strings.txt");
		if (array == null)
		{
			return;
		}
		Dictionary<ulong, string> dictionary = EnsureIndex(game);
		lock (SyncRoot)
		{
			string[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				string[] array3 = array2[i].Split('=');
				if (array3.Length != 0)
				{
					string text = array3[0].Trim();
					if (!string.IsNullOrEmpty(text) && !text.StartsWith("//"))
					{
						ulong key = FnvHash.GenHash(text);
						dictionary[key] = text;
					}
					_ = array3.Length;
					_ = 1;
				}
			}
		}
	}
}
