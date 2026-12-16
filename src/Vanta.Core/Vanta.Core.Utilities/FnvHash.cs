using System;
using System.ComponentModel;

namespace Vanta.Core.Utilities;

[TypeConverter(typeof(ExpandableObjectConverter))]
public struct FnvHash : IEquatable<FnvHash>
{
	public ulong Hash;

	private static readonly ulong FnvHashInitial = 14695981039346656037uL;

	private static readonly ulong FnvHashPrime = 1099511628211uL;

	public string Hex => Hash.ToString("X").PadLeft(16, '0');

	public string Dec => Hash.ToString();

	public string Str => ToString();

	public FnvHash(ulong h)
	{
		Hash = h;
	}

	public FnvHash(string str)
	{
		Hash = GenHash(str);
	}

	public override string ToString()
	{
		if (Hash == 0L)
		{
			return "";
		}
		if (Hash == FnvHashInitial)
		{
			return "";
		}
		string text = FnvIndex.TryGetString(Hash);
		if (!string.IsNullOrEmpty(text))
		{
			return text;
		}
		return "0x" + Hex;
	}

	public static implicit operator ulong(FnvHash h)
	{
		return h.Hash;
	}

	public static implicit operator FnvHash(ulong v)
	{
		return new FnvHash(v);
	}

	public static ulong GenHash(string text)
	{
		if (text == null)
		{
			return FnvHashInitial;
		}
		ulong num = FnvHashInitial;
		for (int i = 0; i < text.Length; i++)
		{
			num = (num ^ text[i]) * FnvHashPrime;
		}
		return num;
	}

	public static ulong GenHash(byte[] data)
	{
		if (data == null)
		{
			return FnvHashInitial;
		}
		ulong num = FnvHashInitial;
		for (int i = 0; i < data.Length; i++)
		{
			num = (num ^ data[i]) * FnvHashPrime;
		}
		return num;
	}

	public bool Equals(FnvHash other)
	{
		return Hash == other.Hash;
	}

	public override bool Equals(object obj)
	{
		if (obj is FnvHash fnvHash)
		{
			return Hash == (ulong)fnvHash;
		}
		return false;
	}

	public override int GetHashCode()
	{
		return (int)Hash;
	}
}
