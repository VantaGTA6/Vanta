using System.Collections.Generic;
using System.Text;
using Vanta.Core.Engine;

namespace Vanta.Core.Utilities;

public static class JenkIndex
{
	public static Dictionary<string, Dictionary<uint, string>> Index = new Dictionary<string, Dictionary<uint, string>>();

	private static object SyncRoot = new object();

	public static Setting LowerCaseCollisionsSetting = Settings.Register("Hashing.Jenkins.LowerCaseCollisions", SettingType.Bool, false, requireRestart: true);

	public static Dictionary<uint, string> EnsureIndex(string category)
	{
		lock (SyncRoot)
		{
			if (!Index.TryGetValue(category, out var value))
			{
				value = new Dictionary<uint, string>();
				Index[category] = value;
			}
			return value;
		}
	}

	public static bool Ensure(string str, string category = "")
	{
		Dictionary<uint, string> dictionary = EnsureIndex(category);
		uint num = JenkHash.GenHash(str);
		if (num == 0)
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

	public static string TryGetString(uint hash, string category = "")
	{
		lock (SyncRoot)
		{
			Dictionary<uint, string> value2;
			string value3;
			if (string.IsNullOrEmpty(category))
			{
				foreach (KeyValuePair<string, Dictionary<uint, string>> item in Index)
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

	public static string TryGetStringNoCollision(uint hash)
	{
		lock (SyncRoot)
		{
			foreach (KeyValuePair<string, Dictionary<uint, string>> item in Index)
			{
				if (!(item.Key == "Collisions") && item.Value.TryGetValue(hash, out var value))
				{
					return value;
				}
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
		Dictionary<uint, string> dictionary = EnsureIndex(game);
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
						uint key = JenkHash.GenHash(text);
						dictionary[key] = text;
					}
					_ = array3.Length;
					_ = 1;
				}
			}
		}
	}

	public static string GenerateCollision(JenkHash hash, bool forceLower = false)
	{
		bool flag = LowerCaseCollisionsSetting.GetBool() | forceLower;
		string text = "0x" + hash.Hex;
		string text2 = "_" + text;
		if (flag)
		{
			text2 = text2.ToLowerInvariant();
		}
		uint hash2 = hash.Hash;
		hash2 *= 1073709057;
		hash2 ^= (hash2 >> 11) ^ (hash2 >> 22);
		hash2 *= 954437177;
		int num = text2.Length;
		while (num > 0)
		{
			hash2 ^= (hash2 >> 6) ^ (hash2 >> 12) ^ (hash2 >> 18) ^ (hash2 >> 24) ^ (hash2 >> 30);
			hash2 *= 3222273025u;
			hash2 -= (byte)text2[--num];
		}
		byte[] array = ((!flag) ? new byte[7] { 65, 65, 65, 65, 65, 65, 65 } : new byte[8] { 97, 97, 97, 97, 97, 97, 97, 97 });
		bool flag2 = (flag ? FindHashPreImageLower(hash2, array, 7) : FindHashPreImage(hash2, array, 6));
		string text3 = Encoding.ASCII.GetString(array) + text2;
		uint num2 = JenkHash.GenHash(text3);
		if (flag2 && num2 == (uint)hash)
		{
			Ensure(text3, "Collisions");
			return text3;
		}
		return "HASH_ERROR_" + text;
	}

	private static bool FindHashPreImage(uint hash, byte[] buf, int depth)
	{
		hash ^= (hash >> 6) ^ (hash >> 12) ^ (hash >> 18) ^ (hash >> 24) ^ (hash >> 30);
		hash *= 3222273025u;
		switch (depth)
		{
		case 0:
			switch (hash)
			{
			default:
				return false;
			case 91u:
			case 92u:
			case 93u:
			case 94u:
			case 95u:
			case 96u:
				return false;
			case 65u:
			case 66u:
			case 67u:
			case 68u:
			case 69u:
			case 70u:
			case 71u:
			case 72u:
			case 73u:
			case 74u:
			case 75u:
			case 76u:
			case 77u:
			case 78u:
			case 79u:
			case 80u:
			case 81u:
			case 82u:
			case 83u:
			case 84u:
			case 85u:
			case 86u:
			case 87u:
			case 88u:
			case 89u:
			case 90u:
			case 97u:
			case 98u:
			case 99u:
			case 100u:
			case 101u:
			case 102u:
			case 103u:
			case 104u:
			case 105u:
			case 106u:
			case 107u:
			case 108u:
			case 109u:
			case 110u:
			case 111u:
			case 112u:
			case 113u:
			case 114u:
			case 115u:
			case 116u:
			case 117u:
			case 118u:
			case 119u:
			case 120u:
			case 121u:
			case 122u:
				buf[0] = (byte)hash;
				return true;
			}
		case 1:
			if (hash > 127246)
			{
				return false;
			}
			break;
		case 2:
			if (hash > 132339012)
			{
				return false;
			}
			break;
		}
		for (int i = 0; i < "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz".Length; i++)
		{
			byte b = (byte)"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz"[i];
			if (FindHashPreImage(hash - b, buf, depth - 1))
			{
				buf[depth] = b;
				return true;
			}
		}
		return false;
	}

	private static bool FindHashPreImageLower(uint hash, byte[] buf, int depth)
	{
		hash ^= (hash >> 6) ^ (hash >> 12) ^ (hash >> 18) ^ (hash >> 24) ^ (hash >> 30);
		hash *= 3222273025u;
		switch (depth)
		{
		case 0:
			if (hash < 97 || hash > 122)
			{
				return false;
			}
			buf[0] = (byte)hash;
			return true;
		case 1:
			if (hash > 127246)
			{
				return false;
			}
			break;
		case 2:
			if (hash > 132339012)
			{
				return false;
			}
			break;
		}
		for (int i = 0; i < "abcdefghijklmnopqrstuvwxyz".Length; i++)
		{
			byte b = (byte)"abcdefghijklmnopqrstuvwxyz"[i];
			if (FindHashPreImageLower(hash - b, buf, depth - 1))
			{
				buf[depth] = b;
				return true;
			}
		}
		return false;
	}
}
