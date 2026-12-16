using System.Collections.Generic;
using System.IO;
using Vanta.Core.Utilities;

namespace Vanta.Core.Formats.Nif;

public class NifReader : DataReader
{
	public NiFile File;

	public NiHeader Header;

	public NiFileVersion Version;

	public uint UserVersion;

	public uint UserVersion2;

	public List<NiPtrBase> Ptrs = new List<NiPtrBase>();

	public NifReader(Stream input, NiFile file, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(input, endianess)
	{
		File = file;
	}

	public void ResolvePtrs(Dictionary<uint, NiObject> objmap)
	{
		foreach (NiPtrBase ptr in Ptrs)
		{
			if (objmap.TryGetValue(ptr.Ptr, out var value))
			{
				ptr.Set(value);
			}
		}
	}

	public NiPtr<T> ReadPtr<T>() where T : NiObject
	{
		NiPtr<T> niPtr = new NiPtr<T>();
		niPtr.Read(this);
		if (niPtr.Ptr != uint.MaxValue)
		{
			Ptrs.Add(niPtr);
			return niPtr;
		}
		return null;
	}

	public NiPtr<T>[] ReadPtrArr<T>(uint count) where T : NiObject
	{
		if (count == 0)
		{
			return null;
		}
		NiPtr<T>[] array = new NiPtr<T>[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadPtr<T>();
		}
		return array;
	}

	public bool ReadBoolNi()
	{
		if (Version <= NiFileVersion.V4_1_0_1)
		{
			return ReadUInt32() != 0;
		}
		return ReadByte() != 0;
	}

	public string ReadIndexString()
	{
		if (Version >= NiFileVersion.V20_1_0_3)
		{
			uint i = ReadUInt32();
			return Header.GetString(i);
		}
		return ReadString4bLen();
	}

	public string[] ReadIndexStrings(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		string[] array = new string[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadIndexString();
		}
		return array;
	}

	public T ReadNif<T>() where T : INifReadable, new()
	{
		T result = new T();
		result.Read(this);
		return result;
	}

	public T[] ReadNifArray<T>(uint count) where T : INifReadable, new()
	{
		if (count == 0)
		{
			return null;
		}
		T[] array = new T[count];
		for (int i = 0; i < count; i++)
		{
			T val = new T();
			val.Read(this);
			array[i] = val;
		}
		return array;
	}
}
