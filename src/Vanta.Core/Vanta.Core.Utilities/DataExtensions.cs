using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Vanta.Core.Utilities;

public static class DataExtensions
{
	public static string ReadStringNullTerminated(this BinaryReader r)
	{
		List<byte> list = new List<byte>();
		for (byte b = r.ReadByte(); b != 0; b = r.ReadByte())
		{
			list.Add(b);
		}
		return Encoding.UTF8.GetString(list.ToArray());
	}

	public static void WriteStringNullTerminated(this BinaryWriter w, string s)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(s);
		w.Write(bytes);
		w.Write((byte)0);
	}
}
