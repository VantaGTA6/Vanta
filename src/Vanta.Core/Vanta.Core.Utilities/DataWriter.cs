using System;
using System.IO;
using System.Numerics;
using System.Text;

namespace Vanta.Core.Utilities;

public class DataWriter : BinaryWriter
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

	public DataWriter(Stream output, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(output)
	{
		Endianess = endianess;
	}

	public DataWriter(Stream output, Encoding encoding, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(output, encoding)
	{
		Endianess = endianess;
	}

	public DataWriter(Stream output, Encoding encoding, bool leaveOpen, DataEndianess endianess = DataEndianess.LittleEndian)
		: base(output, encoding, leaveOpen)
	{
		Endianess = endianess;
	}

	public void WriteBytesReversed(byte[] bytes)
	{
		Array.Reverse(bytes);
		Write(bytes);
	}

	public override void Write(short value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(ushort value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(int value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(uint value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(long value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(ulong value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(float value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public override void Write(double value)
	{
		if (Endianess == DataEndianess.BigEndian)
		{
			WriteBytesReversed(BitConverter.GetBytes(value));
		}
		else
		{
			base.Write(value);
		}
	}

	public void Write(string value, bool nullTerminated)
	{
		if (nullTerminated)
		{
			foreach (char c in value)
			{
				Write((byte)c);
			}
			Write((byte)0);
		}
		else
		{
			Write(value);
		}
	}

	public void Write(Vector2 value)
	{
		Write(value.X);
		Write(value.Y);
	}

	public void Write(Vector3 value)
	{
		Write(value.X);
		Write(value.Y);
		Write(value.Z);
	}

	public void Write(Vector4 value)
	{
		Write(value.X);
		Write(value.Y);
		Write(value.Z);
		Write(value.W);
	}

	public void Write(Matrix4x4 value)
	{
		Write(value.M11);
		Write(value.M21);
		Write(value.M31);
		Write(value.M41);
		Write(value.M12);
		Write(value.M22);
		Write(value.M32);
		Write(value.M42);
		Write(value.M13);
		Write(value.M23);
		Write(value.M33);
		Write(value.M43);
		Write(value.M14);
		Write(value.M24);
		Write(value.M34);
		Write(value.M44);
	}

	public unsafe void WriteStruct<T>(T value) where T : unmanaged
	{
		byte[] array = new byte[sizeof(T)];
		BufferUtil.WriteStruct(array, 0, ref value);
		Write(array);
	}

	public unsafe void WriteStructs<T>(T[] arr) where T : unmanaged
	{
		if (arr != null)
		{
			byte[] array = new byte[sizeof(T) * arr.Length];
			BufferUtil.WriteArray(array, 0, arr);
			Write(array);
		}
	}

	public unsafe void WriteStructArray<T>(T[] arr) where T : unmanaged
	{
		if (arr == null)
		{
			Write(0);
			return;
		}
		Write(arr.Length);
		byte[] array = new byte[sizeof(T) * arr.Length];
		BufferUtil.WriteArray(array, 0, arr);
		Write(array);
	}

	public void WriteObject<T>(T value) where T : IDataReadWrite
	{
		value.Write(this);
	}

	public void WriteArray<T>(T[] arr, Action<DataWriter, T> writeFunc)
	{
		if (arr != null)
		{
			for (int i = 0; i < arr.Length; i++)
			{
				writeFunc(this, arr[i]);
			}
		}
	}
}
