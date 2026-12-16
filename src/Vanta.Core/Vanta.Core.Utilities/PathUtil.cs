using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Vanta.Core.Utilities;

public static class PathUtil
{
	public static string GetCommonFolder(IEnumerable<string> files)
	{
		if (files == null)
		{
			return null;
		}
		string text = null;
		CompareInfo compareInfo = CultureInfo.InvariantCulture.CompareInfo;
		char directorySeparatorChar = Path.DirectorySeparatorChar;
		foreach (string file in files)
		{
			string text2 = file?.Replace('/', directorySeparatorChar);
			if (string.IsNullOrEmpty(text2))
			{
				continue;
			}
			string text3 = text2;
			if (!Path.EndsInDirectorySeparator(text2))
			{
				text3 = Path.GetDirectoryName(text2) + directorySeparatorChar;
			}
			if (string.IsNullOrEmpty(text))
			{
				text = text3;
				continue;
			}
			int num = Math.Min(text.Length, text3.Length);
			int num2 = -1;
			for (int i = 0; i < num && compareInfo.Compare(text, i, 1, text3, i, 1, CompareOptions.OrdinalIgnoreCase) == 0; i++)
			{
				num2 = i;
			}
			if (num2 < 0)
			{
				return null;
			}
			string text4 = text.Substring(0, num2 + 1);
			if (!Path.EndsInDirectorySeparator(text4))
			{
				text4 = Path.GetDirectoryName(text4) + directorySeparatorChar;
			}
			text = text4;
		}
		return text;
	}
}
