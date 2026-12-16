using System;
using System.IO;
using System.Numerics;
using System.Reflection;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public abstract class MetaNodeReader
{
	public MetaNode CurrentNode;

	public string ExternalsFolder;

	public object CustomContext;

	public virtual void ReadRoot<T>(string id, T n) where T : MetaNode, new()
	{
		if (BeginNode(id))
		{
			MetaNode currentNode = CurrentNode;
			CurrentNode = n;
			n.Read(this);
			EndNode(id);
			CurrentNode = currentNode;
		}
	}

	public virtual T ReadNode<T>(string id, Func<string, T> createFunc = null) where T : MetaNode, new()
	{
		if (!BeginNode(id))
		{
			return default;
		}
		T val;
		if (createFunc != null)
		{
			string arg = ReadString("@type");
			val = createFunc(arg);
		}
		else
		{
			val = new T();
		}
		MetaNode currentNode = CurrentNode;
		CurrentNode = val;
		val.Read(this);
		EndNode(id);
		CurrentNode = currentNode;
		return val;
	}

	public virtual T ReadStruct<T>(string id, T def = default(T)) where T : unmanaged
	{
		if (!BeginNode(id))
		{
			return def;
		}
		T result = ReadStructProc<T>();
		EndNode(id);
		return result;
	}

	public virtual T ReadStructProc<T>() where T : unmanaged
	{
		object obj = default(T);
		FieldInfo[] fields = obj.GetType().GetFields();
		foreach (FieldInfo fieldInfo in fields)
		{
			string name = fieldInfo.Name;
			Type fieldType = fieldInfo.FieldType;
			if (fieldType.IsEnum)
			{
				string value = ReadString(name);
				Enum.TryParse(fieldType, value, out object result);
				fieldInfo.SetValue(obj, result);
			}
			else
			{
				object value2 = ReadBasicType(name, fieldType.Name);
				fieldInfo.SetValue(obj, value2);
			}
		}
		return (T)obj;
	}

	public virtual T ReadEnum<T>(string id, T def = default(T)) where T : struct
	{
		if (Enum.TryParse<T>(ReadString(id), out var result))
		{
			return result;
		}
		return def;
	}

	public virtual T[] ReadEnumArray<T>(string id) where T : struct
	{
		string[] array = ReadStringArray(id);
		if (array == null)
		{
			return null;
		}
		T[] array2 = new T[array.Length];
		for (int i = 0; i < array2.Length; i++)
		{
			Enum.TryParse<T>(array[i], out array2[i]);
		}
		return array2;
	}

	public virtual object ReadBasicType(string id, string typename)
	{
		return typename switch
		{
			"Boolean" => (object)ReadBool(id), 
			"Byte" => ReadByte(id, 0), 
			"SByte" => ReadSByte(id, 0), 
			"Int16" => ReadInt16(id, 0), 
			"Int32" => ReadInt32(id), 
			"Int64" => ReadInt64(id, 0L), 
			"UInt16" => ReadUInt16(id, 0), 
			"UInt32" => ReadUInt32(id), 
			"UInt64" => ReadUInt64(id, 0uL), 
			"Single" => ReadSingle(id), 
			"Double" => ReadDouble(id), 
			"String" => ReadString(id), 
			"Colour" => ReadColour(id, default(Colour)), 
			"ColourF" => ReadColourF(id, default(ColourF)), 
			"Vector2" => ReadVector2(id, default(Vector2)), 
			"Vector3" => ReadVector3(id, default(Vector3)), 
			"Vector4" => ReadVector4(id, default(Vector4)), 
			"Matrix3x4" => ReadMatrix3x4(id, default(Matrix3x4)), 
			"Matrix4x4" => ReadMatrix4x4(id, default(Matrix4x4)), 
			"JenkHash" => ReadJenkHash(id, default(JenkHash)), 
			"Boolean[]" => ReadBoolArray(id), 
			"Byte[]" => ReadByteArray(id), 
			"SByte[]" => ReadSByteArray(id), 
			"Int16[]" => ReadInt16Array(id), 
			"Int32[]" => ReadInt32Array(id), 
			"Int64[]" => ReadInt64Array(id), 
			"UInt16[]" => ReadUInt16Array(id), 
			"UInt32[]" => ReadUInt32Array(id), 
			"UInt64[]" => ReadUInt64Array(id), 
			"Single[]" => ReadSingleArray(id), 
			"Double[]" => ReadDoubleArray(id), 
			"String[]" => ReadStringArray(id), 
			"Colour[]" => ReadColourArray(id), 
			"ColourF[]" => ReadColourFArray(id), 
			"Vector2[]" => ReadVector2Array(id), 
			"Vector3[]" => ReadVector3Array(id), 
			"Vector4[]" => ReadVector4Array(id), 
			"Matrix3x4[]" => ReadMatrix3x4Array(id), 
			"Matrix4x4[]" => ReadMatrix4x4Array(id), 
			"JenkHash[]" => ReadJenkHashArray(id), 
			_ => null, 
		};
	}

	public abstract bool ReadBool(string id, bool def = false);

	public abstract byte ReadByte(string id, byte def = 0);

	public abstract sbyte ReadSByte(string id, sbyte def = 0);

	public abstract short ReadInt16(string id, short def = 0);

	public abstract int ReadInt32(string id, int def = 0);

	public abstract long ReadInt64(string id, long def = 0L);

	public abstract ushort ReadUInt16(string id, ushort def = 0);

	public abstract uint ReadUInt32(string id, uint def = 0u);

	public abstract ulong ReadUInt64(string id, ulong def = 0uL);

	public abstract float ReadSingle(string id, float def = 0f);

	public abstract double ReadDouble(string id, double def = 0.0);

	public abstract string ReadString(string id, string def = null);

	public abstract Colour ReadColour(string id, in Colour def = default(Colour));

	public abstract ColourF ReadColourF(string id, in ColourF def = default(ColourF));

	public abstract Vector2 ReadVector2(string id, in Vector2 def = default(Vector2));

	public abstract Vector3 ReadVector3(string id, in Vector3 def = default(Vector3));

	public abstract Vector4 ReadVector4(string id, in Vector4 def = default(Vector4));

	public abstract Matrix3x4 ReadMatrix3x4(string id, in Matrix3x4 def = default(Matrix3x4));

	public abstract Matrix4x4 ReadMatrix4x4(string id, in Matrix4x4 def = default(Matrix4x4));

	public abstract JenkHash ReadJenkHash(string id, in JenkHash def = default(JenkHash));

	public abstract bool[] ReadBoolArray(string id);

	public abstract byte[] ReadByteArray(string id);

	public abstract sbyte[] ReadSByteArray(string id);

	public abstract short[] ReadInt16Array(string id);

	public abstract int[] ReadInt32Array(string id);

	public abstract long[] ReadInt64Array(string id);

	public abstract ushort[] ReadUInt16Array(string id);

	public abstract uint[] ReadUInt32Array(string id);

	public abstract ulong[] ReadUInt64Array(string id);

	public abstract float[] ReadSingleArray(string id);

	public abstract double[] ReadDoubleArray(string id);

	public abstract string[] ReadStringArray(string id);

	public abstract Colour[] ReadColourArray(string id);

	public abstract ColourF[] ReadColourFArray(string id);

	public abstract Vector2[] ReadVector2Array(string id);

	public abstract Vector3[] ReadVector3Array(string id);

	public abstract Vector4[] ReadVector4Array(string id);

	public abstract Matrix3x4[] ReadMatrix3x4Array(string id);

	public abstract Matrix4x4[] ReadMatrix4x4Array(string id);

	public abstract JenkHash[] ReadJenkHashArray(string id);

	public abstract T[] ReadStructArray<T>(string id) where T : unmanaged;

	public abstract T[] ReadNodeArray<T>(string id, Func<string, T> createFunc = null) where T : MetaNode, new();

	public abstract T[][] ReadNodeArrays<T>(string id, Func<string, T> createFunc = null) where T : MetaNode, new();

	protected abstract bool BeginNode(string id);

	protected abstract void EndNode(string id);

	public byte[] ReadExternal(string filename)
	{
		if (string.IsNullOrEmpty(filename))
		{
			return null;
		}
		if (string.IsNullOrEmpty(ExternalsFolder))
		{
			return null;
		}
		string path = Path.Combine(ExternalsFolder, filename);
		if (!File.Exists(path))
		{
			return null;
		}
		return File.ReadAllBytes(path);
	}
}
