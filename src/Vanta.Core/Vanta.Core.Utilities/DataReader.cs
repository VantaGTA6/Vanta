using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class DataReader : BinaryReader
{
	public DataEndianess Endianess;

	public virtual long Length => BaseStream.Length;

	public virtual long Position
	{
		get
		{
			return BaseStream.Position;
		}
		set
		{
			BaseStream.Position = value;
		}
	}

	public DataReader(Stream input, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(input)
	{
		Endianess = endianess;
	}

	public DataReader(Stream input, Encoding encoding, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(input, encoding)
	{
		Endianess = endianess;
	}

	public DataReader(Stream input, Encoding encoding, bool leaveOpen, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(input, encoding, leaveOpen)
	{
		Endianess = endianess;
	}

	public byte[] ReadBytesReversed(int count)
	{
		byte[] array = ReadBytes(count);
		Array.Reverse(array);
		return array;
	}

	public override short ReadInt16()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToInt16(ReadBytesReversed(2), 0);
		}
		return base.ReadInt16();
	}

	public override ushort ReadUInt16()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToUInt16(ReadBytesReversed(2), 0);
		}
		return base.ReadUInt16();
	}

	public override int ReadInt32()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToInt32(ReadBytesReversed(4), 0);
		}
		return base.ReadInt32();
	}

	public override uint ReadUInt32()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToUInt32(ReadBytesReversed(4), 0);
		}
		return base.ReadUInt32();
	}

	public override long ReadInt64()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToInt64(ReadBytesReversed(8), 0);
		}
		return base.ReadInt64();
	}

	public override ulong ReadUInt64()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToUInt64(ReadBytesReversed(8), 0);
		}
		return base.ReadUInt64();
	}

	public override float ReadSingle()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToSingle(ReadBytesReversed(4), 0);
		}
		return base.ReadSingle();
	}

	public override double ReadDouble()
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			return BitConverter.ToDouble(ReadBytesReversed(8), 0);
		}
		return base.ReadDouble();
	}

	public string ReadString(bool nullTerminated)
	{
		if (nullTerminated)
		{
			List<byte> list = new List<byte>();
			for (byte b = ReadByte(); b != 0; b = ReadByte())
			{
				list.Add(b);
			}
			return Encoding.UTF8.GetString(list.ToArray());
		}
		return base.ReadString();
	}

	public string ReadString(bool nullTerminated, Encoding encoding)
	{
		if (nullTerminated)
		{
			List<byte> list = new List<byte>();
			for (byte b = ReadByte(); b != 0; b = ReadByte())
			{
				list.Add(b);
			}
			return encoding.GetString(list.ToArray());
		}
		return base.ReadString();
	}

	public string ReadStringSizeOf(int count)
	{
		long position = BaseStream.Position;
		List<byte> list = new List<byte>();
		byte b = ReadByte();
		while (b != 0 && list.Count < count)
		{
			list.Add(b);
			b = ReadByte();
		}
		BaseStream.Position = position + count;
		return Encoding.UTF8.GetString(list.ToArray());
	}

	public string ReadString1bLen()
	{
		byte count = ReadByte();
		byte[] bytes = ReadBytes(count);
		return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
	}

	public string ReadString2bLen()
	{
		ushort count = ReadUInt16();
		byte[] bytes = ReadBytes(count);
		return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
	}

	public string ReadString4bLen()
	{
		int count = ReadInt32();
		_ = 4096;
		byte[] bytes = ReadBytes(count);
		return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
	}

	public string[] ReadString4bArr(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		string[] array = new string[count];
		for (int i = 0; i < count; i++)
		{
			array[i] = ReadString4bLen();
		}
		return array;
	}

	public string ReadLine()
	{
		List<byte> list = new List<byte>();
		for (byte b = ReadByte(); b != 10; b = ReadByte())
		{
			list.Add(b);
		}
		return Encoding.UTF8.GetString(list.ToArray());
	}

	public ushort[] ReadUshorts(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		ushort[] array = new ushort[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadUInt16();
		}
		return array;
	}

	public short[] ReadShorts(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		short[] array = new short[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadInt16();
		}
		return array;
	}

	public uint[] ReadUints(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		uint[] array = new uint[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadUInt32();
		}
		return array;
	}

	public int[] ReadInts(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		int[] array = new int[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadInt32();
		}
		return array;
	}

	public float[] ReadFloats(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		float[] array = new float[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadSingle();
		}
		return array;
	}

	public Vector2[] ReadVector2s(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		Vector2[] array = new Vector2[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadVector2();
		}
		return array;
	}

	public Vector3[] ReadVector3s(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		Vector3[] array = new Vector3[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadVector3();
		}
		return array;
	}

	public Vector4[] ReadVector4s(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		Vector4[] array = new Vector4[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = ReadVector4();
		}
		return array;
	}

	public Colour[] ReadColours(uint count)
	{
		if (count == 0)
		{
			return null;
		}
		Colour[] array = new Colour[count];
		for (uint num = 0u; num < count; num++)
		{
			array[num] = Colour.FromAbgr(ReadUInt32());
		}
		return array;
	}

	public Vector2 ReadVector2()
	{
		return new Vector2
		{
			X = ReadSingle(),
			Y = ReadSingle()
		};
	}

	public Vector3 ReadVector3()
	{
		return new Vector3
		{
			X = ReadSingle(),
			Y = ReadSingle(),
			Z = ReadSingle()
		};
	}

	public Vector4 ReadVector4()
	{
		return new Vector4
		{
			X = ReadSingle(),
			Y = ReadSingle(),
			Z = ReadSingle(),
			W = ReadSingle()
		};
	}

	public Matrix4x4 ReadMatrix4x4()
	{
		return new Matrix4x4
		{
			M11 = ReadSingle(),
			M21 = ReadSingle(),
			M31 = ReadSingle(),
			M41 = ReadSingle(),
			M12 = ReadSingle(),
			M22 = ReadSingle(),
			M32 = ReadSingle(),
			M42 = ReadSingle(),
			M13 = ReadSingle(),
			M23 = ReadSingle(),
			M33 = ReadSingle(),
			M43 = ReadSingle(),
			M14 = ReadSingle(),
			M24 = ReadSingle(),
			M34 = ReadSingle(),
			M44 = ReadSingle()
		};
	}

	public Matrix3x3 ReadMatrix3x3()
	{
		return new Matrix3x3
		{
			M11 = ReadSingle(),
			M21 = ReadSingle(),
			M31 = ReadSingle(),
			M12 = ReadSingle(),
			M22 = ReadSingle(),
			M32 = ReadSingle(),
			M13 = ReadSingle(),
			M23 = ReadSingle(),
			M33 = ReadSingle()
		};
	}

	public Matrix3x4 ReadMatrix3x4()
	{
		return new Matrix3x4
		{
			Row1 = ReadVector4(),
			Row2 = ReadVector4(),
			Row3 = ReadVector4()
		};
	}

	public unsafe T ReadStruct<T>() where T : unmanaged
	{
		return BufferUtil.ReadStruct<T>(ReadBytes(sizeof(T)), 0);
	}

	public unsafe T[] ReadStructs<T>(int count) where T : unmanaged
	{
		return BufferUtil.ReadArray<T>(ReadBytes(sizeof(T) * count), 0, count);
	}

	public T[] ReadStructArray<T>() where T : unmanaged
	{
		int num = ReadInt32();
		if (num <= 0)
		{
			return null;
		}
		return ReadStructs<T>(num);
	}

	public T ReadObject<T>() where T : IDataReadWrite, new()
	{
		T result = new T();
		result.Read(this);
		return result;
	}

	public T[] ReadArray<T>(int count, Func<DataReader, T> readFunc)
	{
		T[] array = new T[count];
		for (int i = 0; i < count; i++)
		{
			array[i] = readFunc(this);
		}
		return array;
	}
}
