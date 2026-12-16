using System;
using System.Collections.Generic;
using System.Text;

namespace Vanta.Core.Utilities;

public static class TextUtil
{
	public static string GetBytesReadable(long i)
	{
		long num = ((i < 0) ? (-i) : i);
		string text;
		double num2;
		if (num >= 1152921504606846976L)
		{
			text = "EB";
			num2 = i >> 50;
		}
		else if (num >= 1125899906842624L)
		{
			text = "PB";
			num2 = i >> 40;
		}
		else if (num >= 1099511627776L)
		{
			text = "TB";
			num2 = i >> 30;
		}
		else if (num >= 1073741824)
		{
			text = "GB";
			num2 = i >> 20;
		}
		else if (num >= 1048576)
		{
			text = "MB";
			num2 = i >> 10;
		}
		else
		{
			if (num < 1024)
			{
				return i.ToString("0 bytes");
			}
			text = "KB";
			num2 = i;
		}
		num2 /= 1024.0;
		string text2 = "0.### ";
		if (num2 > 1000.0)
		{
			text2 = "0";
		}
		else if (num2 > 100.0)
		{
			text2 = "0.#";
		}
		else if (num2 > 10.0)
		{
			text2 = "0.##";
		}
		return num2.ToString(text2) + text;
	}

	public static string GetUTF8Text(byte[] bytes)
	{
		if (bytes == null)
		{
			return string.Empty;
		}
		if (bytes.Length > 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191)
		{
			byte[] array = new byte[bytes.Length - 3];
			for (int i = 3; i < bytes.Length; i++)
			{
				array[i - 3] = bytes[i];
			}
			bytes = array;
		}
		return Encoding.UTF8.GetString(bytes);
	}

	public static string Truncate(string str, int length)
	{
		if (str == null)
		{
			return "";
		}
		if (length < 0)
		{
			return str;
		}
		str = str.Trim();
		if (string.IsNullOrEmpty(str))
		{
			return "";
		}
		int num = str.IndexOf('\n');
		if (num > 0)
		{
			str = str.Substring(0, num).Trim();
		}
		if (str.Length > length)
		{
			str = str.Substring(0, length).Trim() + "...";
		}
		return str;
	}

	public static Dictionary<string, string> GetSimpleDictionary(string text, string rowDelim = ";", string colDelim = ":")
	{
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		string[] array = text?.Split(rowDelim, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array == null)
		{
			return null;
		}
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string[] array3 = array2[i]?.Split(colDelim, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if ((array3?.Length ?? 0) >= 2)
			{
				dictionary[array3[0]] = array3[1];
			}
		}
		return dictionary;
	}
}
