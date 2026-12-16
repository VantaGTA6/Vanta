using System.IO;
using System.Reflection;

namespace Vanta.Core.Utilities;

public class StartupUtil
{
	public static string GetFolder()
	{
		return Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
	}

	public static string GetFilePath(string name)
	{
		return Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), name);
	}

	public static void SaveData(string name, byte[] data)
	{
		File.WriteAllBytes(GetFilePath(name), data);
	}

	public static void SaveString(string name, string text)
	{
		File.WriteAllText(GetFilePath(name), text);
	}

	public static void SaveLines(string name, string[] lines)
	{
		File.WriteAllLines(GetFilePath(name), lines);
	}

	public static byte[] LoadData(string name)
	{
		string filePath = GetFilePath(name);
		if (File.Exists(filePath))
		{
			return File.ReadAllBytes(filePath);
		}
		return null;
	}

	public static string LoadString(string name)
	{
		string filePath = GetFilePath(name);
		if (File.Exists(filePath))
		{
			return File.ReadAllText(filePath);
		}
		return null;
	}

	public static string[] LoadLines(string name)
	{
		string filePath = GetFilePath(name);
		if (File.Exists(filePath))
		{
			return File.ReadAllLines(filePath);
		}
		return null;
	}
}
