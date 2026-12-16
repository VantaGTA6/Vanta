using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class BufferReader
{
	public byte[] Data;

	public ulong Position;

	public virtual int GetDataOffset()
	{
		return (int)Position;
	}

	public byte[] ReadBytes(int count)
	{
		int dataOffset = GetDataOffset();
		byte[] array = new byte[count];
		Buffer.BlockCopy(Data, dataOffset, array, 0, count);
		Position += (ulong)count;
		return array;
	}

	public byte[] ReadBytesReversed(int count)
	{
		byte[] array = ReadBytes(count);
		Array.Reverse(array);
		return array;
	}

	public byte[] ReadBytes(ulong ptr, int count)
	{
		ulong position = Position;
		Position = ptr;
		byte[] result = ReadBytes(count);
		Position = position;
		return result;
	}

	public byte ReadByte()
	{
		byte result = Data[GetDataOffset()];
		Position++;
		return result;
	}

	public short ReadInt16()
	{
		short result = BufferUtil.ReadShort(Data, GetDataOffset());
		Position += 2uL;
		return result;
	}

	public ushort ReadUInt16()
	{
		ushort result = BufferUtil.ReadUshort(Data, GetDataOffset());
		Position += 2uL;
		return result;
	}

	public int ReadInt32()
	{
		int result = BufferUtil.ReadInt(Data, GetDataOffset());
		Position += 4uL;
		return result;
	}

	public uint ReadUInt32()
	{
		uint result = BufferUtil.ReadUint(Data, GetDataOffset());
		Position += 4uL;
		return result;
	}

	public long ReadInt64()
	{
		long result = BufferUtil.ReadLong(Data, GetDataOffset());
		Position += 8uL;
		return result;
	}

	public ulong ReadUInt64()
	{
		ulong result = BufferUtil.ReadUlong(Data, GetDataOffset());
		Position += 8uL;
		return result;
	}

	public Half ReadHalf()
	{
		Half result = BufferUtil.ReadHalf(Data, GetDataOffset());
		Position += 2uL;
		return result;
	}

	public float ReadSingle()
	{
		float result = BufferUtil.ReadSingle(Data, GetDataOffset());
		Position += 4uL;
		return result;
	}

	public double ReadDouble()
	{
		double result = BufferUtil.ReadDouble(Data, GetDataOffset());
		Position += 4uL;
		return result;
	}

	public string ReadStringNullTerminated(Encoding encoding = null)
	{
		List<byte> list = new List<byte>();
		int dataOffset = GetDataOffset();
		byte b = Data[dataOffset];
		uint num = 1u;
		while (b != 0)
		{
			list.Add(b);
			b = Data[dataOffset + num];
			num++;
		}
		Position += num;
		if (encoding == null)
		{
			encoding = Encoding.UTF8;
		}
		return encoding.GetString(list.ToArray());
	}

	public string ReadStringFixedLength(int length, Encoding encoding = null)
	{
		int dataOffset = GetDataOffset();
		length = Math.Min(length, Data.Length - dataOffset);
		if (encoding == null)
		{
			encoding = Encoding.UTF8;
		}
		Position += (ulong)length;
		if (length == 0)
		{
			return null;
		}
		return encoding.GetString(Data, dataOffset, length);
	}

	public string ReadStringFixedLengthTrimmed(int length, Encoding encoding = null)
	{
		string text = ReadStringFixedLength(length, encoding);
		if (string.IsNullOrEmpty(text))
		{
			return "";
		}
		return text.Trim('\0');
	}

	public Vector2 ReadVector2()
	{
		Vector2 result = BufferUtil.ReadVector2(Data, GetDataOffset());
		Position += 8uL;
		return result;
	}

	public Vector2 ReadVector2(ulong position)
	{
		ulong position2 = Position;
		Position = position;
		Vector2 result = ReadVector2();
		Position = position2;
		return result;
	}

	public Vector3 ReadVector3()
	{
		Vector3 result = BufferUtil.ReadVector3(Data, GetDataOffset());
		Position += 12uL;
		return result;
	}

	public Vector3 ReadVector3(ulong position)
	{
		ulong position2 = Position;
		Position = position;
		Vector3 result = ReadVector3();
		Position = position2;
		return result;
	}

	public Vector4 ReadVector4()
	{
		Vector4 result = BufferUtil.ReadVector4(Data, GetDataOffset());
		Position += 16uL;
		return result;
	}

	public Vector4 ReadVector4(ulong position)
	{
		ulong position2 = Position;
		Position = position;
		Vector4 result = ReadVector4();
		Position = position2;
		return result;
	}

	public Colour ReadColour()
	{
		Colour result = BufferUtil.ReadColour(Data, GetDataOffset());
		Position += 4uL;
		return result;
	}

	public Colour ReadColour(ulong position)
	{
		ulong position2 = Position;
		Position = position;
		Colour result = ReadColour();
		Position = position2;
		return result;
	}

	public Matrix4x4 ReadMatrix4x4()
	{
		Matrix4x4 result = BufferUtil.ReadMatrix4x4(Data, GetDataOffset());
		Position += 64uL;
		return result;
	}

	public Matrix4x4 ReadMatrix4x4(ulong position)
	{
		ulong position2 = Position;
		Position = position;
		Matrix4x4 result = ReadMatrix4x4();
		Position = position2;
		return result;
	}

	public Matrix3x4 ReadMatrix3x4()
	{
		Matrix3x4 result = BufferUtil.ReadMatrix3x4(Data, GetDataOffset());
		Position += 48uL;
		return result;
	}

	public Matrix3x4 ReadMatrix3x4(ulong position)
	{
		ulong position2 = Position;
		Position = position;
		Matrix3x4 result = ReadMatrix3x4();
		Position = position2;
		return result;
	}

	public T ReadStruct<T>() where T : unmanaged
	{
		T result = BufferUtil.ReadStruct<T>(Data, GetDataOffset());
		Position += (ulong)Marshal.SizeOf<T>();
		return result;
	}

	public T ReadStruct<T>(ulong position) where T : unmanaged
	{
		ulong position2 = Position;
		Position = position;
		T result = ReadStruct<T>();
		Position = position2;
		return result;
	}

	public T[] ReadStructArray<T>(uint count) where T : unmanaged
	{
		if (Position == 0L)
		{
			return null;
		}
		T[] result = BufferUtil.ReadArray<T>(Data, GetDataOffset(), (int)count);
		Position += (ulong)(count * Marshal.SizeOf<T>());
		return result;
	}

	public T[] ReadStructArray<T>(uint count, ulong position) where T : unmanaged
	{
		if (position == 0L)
		{
			return null;
		}
		ulong position2 = Position;
		Position = position;
		T[] result = ReadStructArray<T>(count);
		Position = position2;
		return result;
	}
}
