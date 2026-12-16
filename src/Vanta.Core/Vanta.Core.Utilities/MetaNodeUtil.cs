using System.IO;
using System.Runtime.CompilerServices;

namespace Vanta.Core.Utilities;

public static class MetaNodeUtil
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static bool IsAttribute(string id)
	{
		return id.StartsWith("@");
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static string GetAttributeName(string id)
	{
		return id.Replace("@", "");
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void EnsureExternalsFolder(string path)
	{
		if (!Directory.Exists(path))
		{
			Directory.CreateDirectory(path);
		}
	}
}
