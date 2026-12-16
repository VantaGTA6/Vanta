using System;
using System.ComponentModel;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct JenkHash : IEquatable<JenkHash>
{
	public uint Hash;

	public string Hex => Hash.ToString("X").PadLeft(8, '0');

	public string Dec => Hash.ToString();

	public string Str => ToString();

	public JenkHash(uint h)
	{
		Hash = h;
	}

	public JenkHash(string str)
	{
		Hash = GenHash(str);
	}

	public override string ToString()
	{
		if (Hash == 0)
		{
			return "";
		}
		string text = JenkIndex.TryGetString(Hash);
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return JenkIndex.GenerateCollision(this);
	}

	public static implicit operator uint(JenkHash h)
	{
		return h.Hash;
	}

	public static implicit operator JenkHash(uint v)
	{
		return new JenkHash(v);
	}

	public static implicit operator JenkHash(string s)
	{
		return new JenkHash(s);
	}

	public static uint GenHash(string text)
	{
		if (text == null)
		{
			return 0u;
		}
		uint num = 0u;
		for (int i = 0; i < text.Length; i++)
		{
			num += (byte)text[i];
			num += num << 10;
			num ^= num >> 6;
		}
		num += num << 3;
		num ^= num >> 11;
		return num + (num << 15);
	}

	public static uint GenHash(byte[] data)
	{
		uint num = 0u;
		for (uint num2 = 0u; num2 < data.Length; num2++)
		{
			num += data[num2];
			num += num << 10;
			num ^= num >> 6;
		}
		num += num << 3;
		num ^= num >> 11;
		return num + (num << 15);
	}

	public bool Equals(JenkHash other)
	{
		return Hash == other.Hash;
	}

	public override bool Equals(object obj)
	{
		if (obj is JenkHash jenkHash)
		{
			return Hash == (uint)jenkHash;
		}
		return false;
	}

	public override int GetHashCode()
	{
		return (int)Hash;
	}
}
