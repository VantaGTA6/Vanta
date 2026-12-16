using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public abstract class MetaNodeWriter
{
	public MetaNode CurrentNode;

	public string ExternalsFolder;

	public object CustomContext;

	public virtual void WriteNode<T>(string id, T n, Func<T, string> typeFunc = null) where T : MetaNode, new()
	{
		if (n != null)
		{
			MetaNode currentNode = CurrentNode;
			CurrentNode = n;
			BeginNode(id);
			if (typeFunc != null)
			{
				string v = typeFunc(n);
				WriteString("@type", v);
			}
			n.Write(this);
			EndNode(id);
			CurrentNode = currentNode;
		}
	}

	public virtual void WriteStruct<T>(string id, in T v) where T : unmanaged
	{
		BeginNode(id);
		FieldInfo[] fields = v.GetType().GetFields();
		foreach (FieldInfo obj in fields)
		{
			string name = obj.Name;
			Type fieldType = obj.FieldType;
			object value = obj.GetValue(v);
			WriteBasicType(name, fieldType.Name, value);
		}
		EndNode(id);
	}

	public virtual void WriteStructFields<T>(in T v) where T : unmanaged
	{
		FieldInfo[] fields = v.GetType().GetFields();
		foreach (FieldInfo obj in fields)
		{
			string name = obj.Name;
			Type fieldType = obj.FieldType;
			object value = obj.GetValue(v);
			if (fieldType.IsEnum)
			{
				WriteString(name, value?.ToString());
			}
			else
			{
				WriteBasicType(name, fieldType.Name, value);
			}
		}
	}

	public virtual void WriteEnum<T>(string id, in T v) where T : struct
	{
		WriteString(id, v.ToString());
	}

	public virtual void WriteEnumArray<T>(string id, in T[] v) where T : struct
	{
		if (v != null)
		{
			string[] array = new string[v.Length];
			for (int i = 0; i < v.Length; i++)
			{
				array[i] = v[i].ToString();
			}
			WriteStringArray(id, array);
		}
	}

	public virtual void WriteBasicType(string id, string typename, object v)
	{
		if (typename == null)
		{
			return;
		}
		switch (typename.Length)
		{
		case 7:
			switch (typename[3])
			{
			case 'l':
				if (typename == "Boolean" && (bool)v)
				{
					WriteBool(id, (bool)v);
				}
				break;
			case 'o':
				if (typename == "ColourF" && (ColourF)v != default(ColourF))
				{
					WriteColourF(id, (ColourF)v);
				}
				break;
			case 't':
				switch (typename)
				{
				case "Vector2":
					if ((Vector2)v != default(Vector2))
					{
						WriteVector2(id, (Vector2)v);
					}
					break;
				case "Vector3":
					if ((Vector3)v != default(Vector3))
					{
						WriteVector3(id, (Vector3)v);
					}
					break;
				case "Vector4":
					if ((Vector4)v != default(Vector4))
					{
						WriteVector4(id, (Vector4)v);
					}
					break;
				case "SByte[]":
					WriteSByteArray(id, v as sbyte[]);
					break;
				}
				break;
			case '1':
				if (typename == "Int16[]")
				{
					WriteInt16Array(id, v as short[]);
				}
				break;
			case '3':
				if (typename == "Int32[]")
				{
					WriteInt32Array(id, v as int[]);
				}
				break;
			case '6':
				if (typename == "Int64[]")
				{
					WriteInt64Array(id, v as long[]);
				}
				break;
			}
			break;
		case 5:
			switch (typename[3])
			{
			case 't':
				if (typename == "SByte" && (sbyte)v != 0)
				{
					WriteSByte(id, (sbyte)v);
				}
				break;
			case '1':
				if (typename == "Int16" && (short)v != 0)
				{
					WriteInt16(id, (short)v);
				}
				break;
			case '3':
				if (typename == "Int32" && (int)v != 0)
				{
					WriteInt32(id, (int)v);
				}
				break;
			case '6':
				if (typename == "Int64" && (long)v != 0L)
				{
					WriteInt64(id, (long)v);
				}
				break;
			}
			break;
		case 6:
			switch (typename[4])
			{
			case '1':
				if (typename == "UInt16" && (ushort)v != 0)
				{
					WriteUInt16(id, (ushort)v);
				}
				break;
			case '3':
				if (typename == "UInt32" && (uint)v != 0)
				{
					WriteUInt32(id, (uint)v);
				}
				break;
			case '6':
				if (typename == "UInt64" && (ulong)v != 0L)
				{
					WriteUInt64(id, (ulong)v);
				}
				break;
			case 'l':
				if (!(typename == "Single"))
				{
					if (typename == "Double" && (double)v != 0.0)
					{
						WriteDouble(id, (double)v);
					}
				}
				else if ((float)v != 0f)
				{
					WriteSingle(id, (float)v);
				}
				break;
			case 'n':
				if (typename == "String" && (string)v != null)
				{
					WriteString(id, (string)v);
				}
				break;
			case 'u':
				if (typename == "Colour" && (Colour)v != default(Colour))
				{
					WriteColour(id, (Colour)v);
				}
				break;
			case '[':
				if (typename == "Byte[]")
				{
					WriteByteArray(id, v as byte[]);
				}
				break;
			}
			break;
		case 9:
			switch (typename[6])
			{
			case '3':
				if (!(typename == "Matrix3x4"))
				{
					if (typename == "Vector3[]")
					{
						WriteVector3Array(id, v as Vector3[]);
					}
				}
				else if ((Matrix3x4)v != default(Matrix3x4))
				{
					WriteMatrix3x4(id, (Matrix3x4)v);
				}
				break;
			case '4':
				if (!(typename == "Matrix4x4"))
				{
					if (typename == "Vector4[]")
					{
						WriteVector4Array(id, v as Vector4[]);
					}
				}
				else if ((Matrix4x4)v != default(Matrix4x4))
				{
					WriteMatrix4x4(id, (Matrix4x4)v);
				}
				break;
			case 'n':
				if (typename == "Boolean[]")
				{
					WriteBoolArray(id, v as bool[]);
				}
				break;
			case 'F':
				if (typename == "ColourF[]")
				{
					WriteColourFArray(id, v as ColourF[]);
				}
				break;
			case '2':
				if (typename == "Vector2[]")
				{
					WriteVector2Array(id, v as Vector2[]);
				}
				break;
			}
			break;
		case 8:
			switch (typename[4])
			{
			case 'H':
				if (typename == "JenkHash" && (uint)(JenkHash)v != 0)
				{
					WriteJenkHash(id, (JenkHash)v);
				}
				break;
			case '1':
				if (typename == "UInt16[]")
				{
					WriteUInt16Array(id, v as ushort[]);
				}
				break;
			case '3':
				if (typename == "UInt32[]")
				{
					WriteUInt32Array(id, v as uint[]);
				}
				break;
			case '6':
				if (typename == "UInt64[]")
				{
					WriteUInt64Array(id, v as ulong[]);
				}
				break;
			case 'l':
				if (!(typename == "Single[]"))
				{
					if (typename == "Double[]")
					{
						WriteDoubleArray(id, v as double[]);
					}
				}
				else
				{
					WriteSingleArray(id, v as float[]);
				}
				break;
			case 'n':
				if (typename == "String[]")
				{
					WriteStringArray(id, v as string[]);
				}
				break;
			case 'u':
				if (typename == "Colour[]")
				{
					WriteColourArray(id, v as Colour[]);
				}
				break;
			}
			break;
		case 11:
			switch (typename[6])
			{
			case '3':
				if (typename == "Matrix3x4[]")
				{
					WriteMatrix3x4Array(id, v as Matrix3x4[]);
				}
				break;
			case '4':
				if (typename == "Matrix4x4[]")
				{
					WriteMatrix4x4Array(id, v as Matrix4x4[]);
				}
				break;
			}
			break;
		case 4:
			if (typename == "Byte" && (byte)v != 0)
			{
				WriteByte(id, (byte)v);
			}
			break;
		case 10:
			if (typename == "JenkHash[]")
			{
				WriteJenkHashArray(id, v as JenkHash[]);
			}
			break;
		}
	}

	public abstract void WriteBool(string id, bool v);

	public abstract void WriteByte(string id, byte v);

	public abstract void WriteSByte(string id, sbyte v);

	public abstract void WriteInt16(string id, short v);

	public abstract void WriteInt32(string id, int v);

	public abstract void WriteInt64(string id, long v);

	public abstract void WriteUInt16(string id, ushort v);

	public abstract void WriteUInt32(string id, uint v);

	public abstract void WriteUInt64(string id, ulong v);

	public abstract void WriteSingle(string id, float v);

	public abstract void WriteDouble(string id, double v);

	public abstract void WriteString(string id, string v);

	public abstract void WriteColour(string id, in Colour v);

	public abstract void WriteColourF(string id, in ColourF v);

	public abstract void WriteVector2(string id, in Vector2 v);

	public abstract void WriteVector3(string id, in Vector3 v);

	public abstract void WriteVector4(string id, in Vector4 v);

	public abstract void WriteMatrix3x4(string id, in Matrix3x4 v);

	public abstract void WriteMatrix4x4(string id, in Matrix4x4 v);

	public abstract void WriteJenkHash(string id, in JenkHash v);

	public abstract void WriteBoolArray(string id, bool[] v);

	public abstract void WriteByteArray(string id, byte[] v);

	public abstract void WriteSByteArray(string id, sbyte[] v);

	public abstract void WriteInt16Array(string id, short[] v);

	public abstract void WriteInt32Array(string id, int[] v);

	public abstract void WriteInt64Array(string id, long[] v);

	public abstract void WriteUInt16Array(string id, ushort[] v);

	public abstract void WriteUInt32Array(string id, uint[] v);

	public abstract void WriteUInt64Array(string id, ulong[] v);

	public abstract void WriteSingleArray(string id, float[] v);

	public abstract void WriteDoubleArray(string id, double[] v);

	public abstract void WriteStringArray(string id, string[] v);

	public abstract void WriteColourArray(string id, Colour[] v);

	public abstract void WriteColourFArray(string id, ColourF[] v);

	public abstract void WriteVector2Array(string id, Vector2[] v);

	public abstract void WriteVector3Array(string id, Vector3[] v);

	public abstract void WriteVector4Array(string id, Vector4[] v);

	public abstract void WriteMatrix3x4Array(string id, Matrix3x4[] v);

	public abstract void WriteMatrix4x4Array(string id, Matrix4x4[] v);

	public abstract void WriteJenkHashArray(string id, JenkHash[] v);

	public abstract void WriteStructArray<T>(string id, T[] v) where T : unmanaged;

	public abstract void WriteNodeArray<T>(string id, T[] v, Func<T, string> typeFunc = null, bool indexAttrs = false) where T : MetaNode, new();

	public abstract void WriteNodeArrays<T>(string id, T[][] v, Func<T, string> typeFunc = null, bool indexAttrs = false) where T : MetaNode, new();

	protected abstract void BeginNode(string id);

	protected abstract void EndNode(string id);

	public void WriteExternal(string filename, byte[] data)
	{
		if (data != null && !string.IsNullOrEmpty(filename) && !string.IsNullOrEmpty(ExternalsFolder))
		{
			MetaNodeUtil.EnsureExternalsFolder(ExternalsFolder);
			File.WriteAllBytes(Path.Combine(ExternalsFolder, filename), data);
		}
	}
}
