using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class BufferWriter
{
	public byte[] Data;

	public ulong Position;

	public void CreateBuffer(int length)
	{
		Data = new byte[length];
	}

	public virtual int GetDataOffset()
	{
		return (int)Position;
	}

	public void WriteBytes(byte[] data)
	{
		if (data != null && data.Length != 0)
		{
			int dataOffset = GetDataOffset();
			Buffer.BlockCopy(data, 0, Data, dataOffset, data.Length);
			Position += (ulong)data.Length;
		}
	}

	public void WriteBytesReversed(byte[] data)
	{
		if (data != null && data.Length != 0)
		{
			byte[] array = new byte[data.Length];
			Buffer.BlockCopy(data, 0, array, 0, data.Length);
			Array.Reverse(array);
			WriteBytes(array);
		}
	}

	public void WriteByte(byte b)
	{
		Data[GetDataOffset()] = b;
		Position++;
	}

	public void WriteInt16(short s)
	{
		BufferUtil.WriteShort(Data, GetDataOffset(), s);
		Position += 2uL;
	}

	public void WriteUInt16(ushort u)
	{
		BufferUtil.WriteUshort(Data, GetDataOffset(), u);
		Position += 2uL;
	}

	public void WriteInt32(int i)
	{
		BufferUtil.WriteInt(Data, GetDataOffset(), i);
		Position += 4uL;
	}

	public void WriteUInt32(uint u)
	{
		BufferUtil.WriteUint(Data, GetDataOffset(), u);
		Position += 4uL;
	}

	public void WriteInt64(long l)
	{
		BufferUtil.WriteLong(Data, GetDataOffset(), l);
		Position += 8uL;
	}

	public void WriteUInt64(ulong u)
	{
		BufferUtil.WriteUlong(Data, GetDataOffset(), u);
		Position += 8uL;
	}

	public void WriteHalf(Half f)
	{
		BufferUtil.WriteHalf(Data, GetDataOffset(), f);
		Position += 2uL;
	}

	public void WriteSingle(float f)
	{
		BufferUtil.WriteSingle(Data, GetDataOffset(), f);
		Position += 4uL;
	}

	public void WriteDouble(double d)
	{
		BufferUtil.WriteDouble(Data, GetDataOffset(), d);
		Position += 8uL;
	}

	public void WriteStringNullTerminated(string s, Encoding encoding = null)
	{
		if (string.IsNullOrEmpty(s))
		{
			WriteByte(0);
			return;
		}
		if (encoding == null)
		{
			encoding = Encoding.UTF8;
		}
		byte[] bytes = encoding.GetBytes(s);
		WriteBytes(bytes);
		WriteByte(0);
	}

	public void WriteStringFixedLength(string str, int length, Encoding encoding = null)
	{
		if (encoding == null)
		{
			encoding = Encoding.UTF8;
		}
		byte[] array = new byte[length];
		byte[] bytes = encoding.GetBytes(str);
		Array.Copy(bytes, array, Math.Min(bytes.Length, length));
		WriteBytes(array);
	}

	public void WriteVector2(Vector2 v)
	{
		BufferUtil.WriteVector2(Data, GetDataOffset(), ref v);
		Position += 8uL;
	}

	public void WriteVector3(Vector3 v)
	{
		BufferUtil.WriteVector3(Data, GetDataOffset(), ref v);
		Position += 12uL;
	}

	public void WriteVector4(Vector4 v)
	{
		BufferUtil.WriteVector4(Data, GetDataOffset(), ref v);
		Position += 16uL;
	}

	public void WriteColour(Colour c)
	{
		BufferUtil.WriteColour(Data, GetDataOffset(), ref c);
		Position += 4uL;
	}

	public void WriteMatrix4x4(Matrix4x4 m)
	{
		BufferUtil.WriteMatrix4x4(Data, GetDataOffset(), ref m);
		Position += 64uL;
	}

	public void WriteMatrix3x4(Matrix3x4 m)
	{
		BufferUtil.WriteMatrix3x4(Data, GetDataOffset(), ref m);
		Position += 48uL;
	}

	public void WriteStruct<T>(T s) where T : unmanaged
	{
		BufferUtil.WriteStruct(Data, GetDataOffset(), ref s);
		Position += (ulong)Marshal.SizeOf<T>();
	}

	public void WriteStructArray<T>(T[] arr) where T : unmanaged
	{
		if (arr != null)
		{
			BufferUtil.WriteArray(Data, GetDataOffset(), arr);
			Position += (ulong)(arr.Length * Marshal.SizeOf<T>());
		}
	}

	public void WritePadding(int alignment)
	{
		int num = (alignment - (int)(Position % (ulong)alignment)) % alignment;
		if (num > 0)
		{
			WriteBytes(new byte[num]);
		}
	}
}
