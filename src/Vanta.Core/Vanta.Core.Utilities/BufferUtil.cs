using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public static class BufferUtil
{
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static int ReadInt(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(int*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static uint ReadUint(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(uint*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static long ReadLong(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(long*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static ulong ReadUlong(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(ulong*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static short ReadShort(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(short*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static ushort ReadUshort(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(ushort*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Half ReadHalf(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Half*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static float ReadSingle(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(float*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static double ReadDouble(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(double*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Vector2 ReadVector2(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Vector2*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Vector3 ReadVector3(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Vector3*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Vector4 ReadVector4(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Vector4*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static ColourF ReadColourF(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(ColourF*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Colour ReadColour(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Colour*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Matrix3x4 ReadMatrix3x4(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Matrix3x4*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Matrix4x4 ReadMatrix4x4(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Matrix4x4*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Quaternion ReadQuaternion(byte[] b, int i)
	{
		fixed (byte* ptr = &b[i])
		{
			return *(Quaternion*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static T ReadStruct<T>(byte[] b, int i) where T : unmanaged
	{
		fixed (byte* ptr = &b[i])
		{
			return *(T*)ptr;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static T[] ReadArray<T>(byte[] b, int i, int c) where T : unmanaged
	{
		if (c == 0)
		{
			return null;
		}
		T[] array = new T[c];
		fixed (T* destination = &array[0])
		{
			int num = sizeof(T) * c;
			int num2 = b.Length - i;
			Marshal.Copy(b, i, (nint)destination, (num <= num2) ? num : num2);
		}
		return array;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteInt(byte[] b, int i, int v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(int*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteUint(byte[] b, int i, uint u)
	{
		fixed (byte* ptr = &b[i])
		{
			*(uint*)ptr = u;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteLong(byte[] b, int i, long u)
	{
		fixed (byte* ptr = &b[i])
		{
			*(long*)ptr = u;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteUlong(byte[] b, int i, ulong u)
	{
		fixed (byte* ptr = &b[i])
		{
			*(ulong*)ptr = u;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteShort(byte[] b, int i, short u)
	{
		fixed (byte* ptr = &b[i])
		{
			*(short*)ptr = u;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteUshort(byte[] b, int i, ushort u)
	{
		fixed (byte* ptr = &b[i])
		{
			*(ushort*)ptr = u;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteHalf(byte[] b, int i, Half f)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Half*)ptr = f;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteSingle(byte[] b, int i, float f)
	{
		fixed (byte* ptr = &b[i])
		{
			*(float*)ptr = f;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteDouble(byte[] b, int i, double f)
	{
		fixed (byte* ptr = &b[i])
		{
			*(double*)ptr = f;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteVector2(byte[] b, int i, ref Vector2 v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Vector2*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteVector3(byte[] b, int i, ref Vector3 v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Vector3*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteVector4(byte[] b, int i, ref Vector4 v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Vector4*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteColourF(byte[] b, int i, ref ColourF c)
	{
		fixed (byte* ptr = &b[i])
		{
			*(ColourF*)ptr = c;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteColour(byte[] b, int i, ref Colour c)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Colour*)ptr = c;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteMatrix3x4(byte[] b, int i, ref Matrix3x4 m)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Matrix3x4*)ptr = m;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteMatrix4x4(byte[] b, int i, ref Matrix4x4 m)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Matrix4x4*)ptr = m;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteQuaternion(byte[] b, int i, ref Quaternion q)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Quaternion*)ptr = q;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteStruct<T>(byte[] b, int i, ref T s) where T : unmanaged
	{
		fixed (byte* ptr = &b[i])
		{
			*(T*)ptr = s;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteArray<T>(byte[] b, int i, T[] a) where T : unmanaged
	{
		if (a != null && a.Length != 0)
		{
			fixed (T* source = &a[0])
			{
				int length = sizeof(T) * a.Length;
				Marshal.Copy((nint)source, b, i, length);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteVector2in(byte[] b, int i, in Vector2 v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Vector2*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteVector3in(byte[] b, int i, in Vector3 v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Vector3*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteVector4in(byte[] b, int i, in Vector4 v)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Vector4*)ptr = v;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteColourFin(byte[] b, int i, in ColourF c)
	{
		fixed (byte* ptr = &b[i])
		{
			*(ColourF*)ptr = c;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteColourin(byte[] b, int i, in Colour c)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Colour*)ptr = c;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteMatrix3x4in(byte[] b, int i, in Matrix3x4 m)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Matrix3x4*)ptr = m;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteMatrix4x4in(byte[] b, int i, in Matrix4x4 m)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Matrix4x4*)ptr = m;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteQuaternionin(byte[] b, int i, in Quaternion q)
	{
		fixed (byte* ptr = &b[i])
		{
			*(Quaternion*)ptr = q;
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static void WriteStructin<T>(byte[] b, int i, in T s) where T : unmanaged
	{
		fixed (byte* ptr = &b[i])
		{
			*(T*)ptr = s;
		}
	}

	public unsafe static byte[] GetByteArray<T>(T[] a) where T : unmanaged
	{
		if (a == null)
		{
			return null;
		}
		byte[] array = new byte[sizeof(T) * a.Length];
		WriteArray(array, 0, a);
		return array;
	}

	public unsafe static byte[] GetByteArray<T>(in T s) where T : unmanaged
	{
		byte[] array = new byte[sizeof(T)];
		fixed (byte* ptr = &array[0])
		{
			*(T*)ptr = s;
		}
		return array;
	}

	public static byte[] Compress(byte[] data, int offset = 0)
	{
		using MemoryStream memoryStream = new MemoryStream();
		using DeflateStream deflateStream = new DeflateStream(memoryStream, CompressionMode.Compress, leaveOpen: true);
		deflateStream.Write(data, offset, data.Length);
		deflateStream.Close();
		byte[] buffer = memoryStream.GetBuffer();
		byte[] array = new byte[memoryStream.Length];
		Array.Copy(buffer, array, array.Length);
		return array;
	}

	public static byte[] Decompress(byte[] data, int offset = 0)
	{
		using MemoryStream memoryStream = new MemoryStream(data);
		memoryStream.Position = offset;
		using DeflateStream deflateStream = new DeflateStream(memoryStream, CompressionMode.Decompress);
		MemoryStream memoryStream2 = new MemoryStream();
		deflateStream.CopyTo(memoryStream2);
		byte[] buffer = memoryStream2.GetBuffer();
		byte[] array = new byte[memoryStream2.Length];
		Array.Copy(buffer, array, array.Length);
		return array;
	}

	public static byte[] DecompressGZip(byte[] data, int offset = 0)
	{
		using MemoryStream memoryStream = new MemoryStream(data);
		memoryStream.Position = offset;
		using GZipStream gZipStream = new GZipStream(memoryStream, CompressionMode.Decompress);
		MemoryStream memoryStream2 = new MemoryStream();
		gZipStream.CopyTo(memoryStream2);
		byte[] buffer = memoryStream2.GetBuffer();
		byte[] array = new byte[memoryStream2.Length];
		Array.Copy(buffer, array, array.Length);
		return array;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ushort SwapBytes(ushort x)
	{
		return (ushort)(((x & 0xFF00) >> 8) | ((x & 0xFF) << 8));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static short SwapBytes(short x)
	{
		return (short)SwapBytes((ushort)x);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint SwapBytes(uint x)
	{
		x = (x >> 16) | (x << 16);
		return ((x & 0xFF00FF00u) >> 8) | ((x & 0xFF00FF) << 8);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static int SwapBytes(int x)
	{
		return (int)SwapBytes((uint)x);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong SwapBytes(ulong x)
	{
		x = ((x & 0xFFFF0000FFFF0000uL) >> 16) | ((x & 0xFFFF0000FFFFL) << 16);
		return ((x & 0xFF00FF00FF00FF00uL) >> 8) | ((x & 0xFF00FF00FF00FFL) << 8);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static ulong SwapBytes(ulong x, bool swap32)
	{
		if (!swap32)
		{
			return SwapBytes(x);
		}
		x = (x >> 32) | (x << 32);
		x = ((x & 0xFFFF0000FFFF0000uL) >> 16) | ((x & 0xFFFF0000FFFFL) << 16);
		return ((x & 0xFF00FF00FF00FF00uL) >> 8) | ((x & 0xFF00FF00FF00FFL) << 8);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long SwapBytes(long x)
	{
		return (long)SwapBytes((ulong)x);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static long SwapBytes(long x, bool swap32)
	{
		return (long)SwapBytes((ulong)x, swap32);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float SwapBytes(float f)
	{
		return GetUintFloat(SwapBytes(GetFloatUint(f)));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2 SwapBytes(Vector2 v)
	{
		float x = SwapBytes(v.X);
		float y = SwapBytes(v.Y);
		return new Vector2(x, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector3 SwapBytes(Vector3 v)
	{
		float x = SwapBytes(v.X);
		float y = SwapBytes(v.Y);
		float z = SwapBytes(v.Z);
		return new Vector3(x, y, z);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector4 SwapBytes(Vector4 v)
	{
		float x = SwapBytes(v.X);
		float y = SwapBytes(v.Y);
		float z = SwapBytes(v.Z);
		float w = SwapBytes(v.W);
		return new Vector4(x, y, z, w);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static Vector2I SwapBytes(Vector2I v)
	{
		int x = SwapBytes(v.X);
		int y = SwapBytes(v.Y);
		return new Vector2I(x, y);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static float GetUintFloat(uint v)
	{
		return *(float*)(&v);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static uint GetFloatUint(float v)
	{
		return *(uint*)(&v);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static string GetUintString(uint v)
	{
		return new string((sbyte*)(&v), 0, 4);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static uint GetStringUint(string s)
	{
		if (s == null)
		{
			return 0u;
		}
		if (s.Length < 4)
		{
			return 0u;
		}
		byte b = (byte)s[0];
		byte b2 = (byte)s[1];
		byte b3 = (byte)s[2];
		byte b4 = (byte)s[3];
		return (uint)(b + (b2 << 8) + (b3 << 16) + (b4 << 24));
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static Half GetUshortHalf(ushort u)
	{
		return *(Half*)(&u);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public unsafe static int GetStructSize<T>() where T : unmanaged
	{
		return sizeof(T);
	}

	public static string ReadStringNullTerminated(byte[] b, int i, Encoding encoding = null)
	{
		List<byte> list = new List<byte>();
		for (byte b2 = b[i]; b2 != 0; b2 = b[i])
		{
			i++;
			list.Add(b2);
		}
		if (encoding == null)
		{
			encoding = Encoding.UTF8;
		}
		return encoding.GetString(list.ToArray());
	}

	public static void WriteStringNullTerminated(byte[] b, int i, string s)
	{
		foreach (char c in s)
		{
			b[i] = (byte)c;
			i++;
		}
		b[i] = 0;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static void Swap<T>(ref T a, ref T b)
	{
		T val = a;
		a = b;
		b = val;
	}
}
