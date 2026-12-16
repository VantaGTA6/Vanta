using System;
using System.ComponentModel;
using System.IO;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct BsaHash
{
	public ulong Hash;

	public string Hex => Hash.ToString("X").PadLeft(16, '0');

	public BsaHash(ulong h)
	{
		Hash = h;
	}

	public BsaHash(string path)
	{
		Hash = GenHash(path);
	}

	public override string ToString()
	{
		if (Hash == 0L)
		{
			return "";
		}
		return "0x" + Hex;
	}

	public static implicit operator ulong(BsaHash h)
	{
		return h.Hash;
	}

	public static implicit operator BsaHash(ulong v)
	{
		return new BsaHash(v);
	}

	public static ulong GenHash(string path)
	{
		if (path == null)
		{
			return 0uL;
		}
		path = path.Replace('/', '\\');
		return GenHash(Path.ChangeExtension(path, null), Path.GetExtension(path));
	}

	public static ulong GenHash(string name, string ext)
	{
		name = name.ToLowerInvariant();
		ext = ext.ToLowerInvariant();
		uint num = BitConverter.ToUInt32(new byte[4]
		{
			(byte)((name.Length != 0) ? name[name.Length - 1] : '\0'),
			(byte)((name.Length >= 3) ? name[name.Length - 2] : '\0'),
			(byte)name.Length,
			(byte)((name.Length != 0) ? name[0] : '\0')
		}, 0);
		switch (ext)
		{
		case ".kf":
			num |= 0x80;
			break;
		case ".nif":
			num |= 0x8000;
			break;
		case ".dds":
			num |= 0x8080;
			break;
		case ".wav":
			num |= 0x80000000u;
			break;
		}
		uint num2 = 0u;
		for (int i = 1; i < name.Length - 2; i++)
		{
			num2 = num2 * 65599 + (byte)name[i];
		}
		uint num3 = 0u;
		for (int j = 0; j < ext.Length; j++)
		{
			num3 = num3 * 65599 + (byte)ext[j];
		}
		return ((ulong)(num2 + num3) << 32) + num;
	}

	public override bool Equals(object obj)
	{
		if (obj is BsaHash bsaHash)
		{
			return Hash == (ulong)bsaHash;
		}
		return false;
	}

	public override int GetHashCode()
	{
		return (int)Hash + (int)(Hash >> 32);
	}
}
