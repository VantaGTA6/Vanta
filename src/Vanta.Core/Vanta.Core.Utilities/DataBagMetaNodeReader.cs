using System;
using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Utilities;

public class DataBagMetaNodeReader : MetaNodeReader
{
	public DataBag2 Bag;

	public Stack<DataBag2> BagStack = new Stack<DataBag2>();

	public static T GetMetaNode<T>(DataBag2 bag, string folder = "") where T : MetaNode, new()
	{
		if (bag == null)
		{
			return default;
		}
		DataBagMetaNodeReader dataBagMetaNodeReader = new DataBagMetaNodeReader();
		dataBagMetaNodeReader.Bag = bag;
		dataBagMetaNodeReader.ExternalsFolder = folder;
		T result = new T();
		result.Read(dataBagMetaNodeReader);
		return result;
	}

	public override T ReadEnum<T>(string id, T def = default(T))
	{
		JenkHash name = new JenkHash(id);
		DataSchemaField dataSchemaField = Bag?.Class?.GetField(name);
		if (dataSchemaField == null)
		{
			return def;
		}
		return dataSchemaField.DataType switch
		{
			DataBagValueType.Enum8 => (T)Enum.ToObject(typeof(T), ReadByte(id, 0)), 
			DataBagValueType.Enum16 => (T)Enum.ToObject(typeof(T), ReadUInt16(id, 0)), 
			DataBagValueType.Enum32 => (T)Enum.ToObject(typeof(T), ReadUInt32(id)), 
			DataBagValueType.Flags32 => (T)Enum.ToObject(typeof(T), ReadUInt32(id)), 
			_ => def, 
		};
	}

	public override T[] ReadEnumArray<T>(string id)
	{
		JenkHash name = new JenkHash(id);
		DataSchemaField dataSchemaField = Bag?.Class?.GetField(name);
		if (dataSchemaField == null)
		{
			return null;
		}
		if (dataSchemaField.ArrayType == DataBagValueType.Enum32)
		{
			uint[] array = ReadUInt32Array(id);
			if (array == null)
			{
				return null;
			}
			T[] array2 = new T[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array2[i] = (T)Enum.ToObject(typeof(T), array[i]);
			}
			return array2;
		}
		return null;
	}

	public override bool ReadBool(string id, bool def = false)
	{
		return Bag.GetBoolean(new JenkHash(id));
	}

	public override byte ReadByte(string id, byte def = 0)
	{
		return Bag.GetUInt8(new JenkHash(id));
	}

	public override sbyte ReadSByte(string id, sbyte def = 0)
	{
		return Bag.GetInt8(new JenkHash(id));
	}

	public override short ReadInt16(string id, short def = 0)
	{
		return Bag.GetInt16(new JenkHash(id));
	}

	public override int ReadInt32(string id, int def = 0)
	{
		return Bag.GetInt32(new JenkHash(id));
	}

	public override long ReadInt64(string id, long def = 0L)
	{
		return Bag.GetInt64(new JenkHash(id));
	}

	public override ushort ReadUInt16(string id, ushort def = 0)
	{
		return Bag.GetUInt16(new JenkHash(id));
	}

	public override uint ReadUInt32(string id, uint def = 0u)
	{
		return Bag.GetUInt32(new JenkHash(id));
	}

	public override ulong ReadUInt64(string id, ulong def = 0uL)
	{
		return Bag.GetUInt64(new JenkHash(id));
	}

	public override float ReadSingle(string id, float def = 0f)
	{
		return Bag.GetFloat(new JenkHash(id));
	}

	public override double ReadDouble(string id, double def = 0.0)
	{
		return Bag.GetDouble(new JenkHash(id));
	}

	public override string ReadString(string id, string def = null)
	{
		JenkHash jenkHash = new JenkHash(id);
		DataSchemaField dataSchemaField = Bag?.Class?.GetField(jenkHash);
		if (dataSchemaField == null)
		{
			return def;
		}
		return dataSchemaField.DataType switch
		{
			DataBagValueType.String => Bag.GetString(jenkHash) ?? def, 
			DataBagValueType.Hash => Bag.GetHash(jenkHash).ToString() ?? def, 
			_ => def, 
		};
	}

	public override Colour ReadColour(string id, in Colour def = default(Colour))
	{
		return Bag.GetStruct<Colour>(new JenkHash(id));
	}

	public override ColourF ReadColourF(string id, in ColourF def = default(ColourF))
	{
		return Bag.GetStruct<ColourF>(new JenkHash(id));
	}

	public override Vector2 ReadVector2(string id, in Vector2 def = default(Vector2))
	{
		return Bag.GetFloat2(new JenkHash(id));
	}

	public override Vector3 ReadVector3(string id, in Vector3 def = default(Vector3))
	{
		return Bag.GetFloat3(new JenkHash(id));
	}

	public override Vector4 ReadVector4(string id, in Vector4 def = default(Vector4))
	{
		return Bag.GetFloat4(new JenkHash(id));
	}

	public override Matrix3x4 ReadMatrix3x4(string id, in Matrix3x4 def = default(Matrix3x4))
	{
		return Bag.GetStruct<Matrix3x4>(new JenkHash(id));
	}

	public override Matrix4x4 ReadMatrix4x4(string id, in Matrix4x4 def = default(Matrix4x4))
	{
		return Bag.GetStruct<Matrix4x4>(new JenkHash(id));
	}

	public override JenkHash ReadJenkHash(string id, in JenkHash def = default(JenkHash))
	{
		return Bag.GetUInt32(new JenkHash(id));
	}

	public override bool[] ReadBoolArray(string id)
	{
		return ReadStructArray<bool>(id);
	}

	public override byte[] ReadByteArray(string id)
	{
		return ReadStructArray<byte>(id);
	}

	public override sbyte[] ReadSByteArray(string id)
	{
		return ReadStructArray<sbyte>(id);
	}

	public override short[] ReadInt16Array(string id)
	{
		return ReadStructArray<short>(id);
	}

	public override int[] ReadInt32Array(string id)
	{
		return ReadStructArray<int>(id);
	}

	public override long[] ReadInt64Array(string id)
	{
		return ReadStructArray<long>(id);
	}

	public override ushort[] ReadUInt16Array(string id)
	{
		return ReadStructArray<ushort>(id);
	}

	public override uint[] ReadUInt32Array(string id)
	{
		return ReadStructArray<uint>(id);
	}

	public override ulong[] ReadUInt64Array(string id)
	{
		return ReadStructArray<ulong>(id);
	}

	public override float[] ReadSingleArray(string id)
	{
		return ReadStructArray<float>(id);
	}

	public override double[] ReadDoubleArray(string id)
	{
		return ReadStructArray<double>(id);
	}

	public override string[] ReadStringArray(string id)
	{
		return Bag.GetArray<string>(new JenkHash(id));
	}

	public override Colour[] ReadColourArray(string id)
	{
		return ReadStructArray<Colour>(id);
	}

	public override ColourF[] ReadColourFArray(string id)
	{
		return ReadStructArray<ColourF>(id);
	}

	public override Vector2[] ReadVector2Array(string id)
	{
		return ReadStructArray<Vector2>(id);
	}

	public override Vector3[] ReadVector3Array(string id)
	{
		return ReadStructArray<Vector3>(id);
	}

	public override Vector4[] ReadVector4Array(string id)
	{
		return ReadStructArray<Vector4>(id);
	}

	public override Matrix3x4[] ReadMatrix3x4Array(string id)
	{
		return ReadStructArray<Matrix3x4>(id);
	}

	public override Matrix4x4[] ReadMatrix4x4Array(string id)
	{
		return ReadStructArray<Matrix4x4>(id);
	}

	public override JenkHash[] ReadJenkHashArray(string id)
	{
		return ReadStructArray<JenkHash>(id);
	}

	public override T[] ReadStructArray<T>(string id)
	{
		JenkHash jenkHash = new JenkHash(id);
		DataSchemaField dataSchemaField = Bag?.Class?.GetField(jenkHash);
		if (dataSchemaField == null)
		{
			return null;
		}
		if (dataSchemaField.ArraySize != 0)
		{
			return Bag.GetEmbeddedArray<T>(jenkHash);
		}
		return Bag.GetArray<T>(jenkHash);
	}

	public override T[] ReadNodeArray<T>(string id, Func<string, T> createFunc = null)
	{
		DataBag2[] array = Bag?.GetBags(new JenkHash(id));
		if (array == null)
		{
			return null;
		}
		T[] array2 = new T[array.Length];
		DataBag2 bag = Bag;
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] != null)
			{
				Bag = array[i];
				T val = new T();
				val.Read(this);
				array2[i] = val;
			}
		}
		Bag = bag;
		return array2;
	}

	public override T[][] ReadNodeArrays<T>(string id, Func<string, T> createFunc = null)
	{
		DataBag2[][] array = Bag?.GetArray<DataBag2[]>(new JenkHash(id));
		if (array == null)
		{
			return null;
		}
		T[][] array2 = new T[array.Length][];
		DataBag2 bag = Bag;
		for (int i = 0; i < array.Length; i++)
		{
			DataBag2[] array3 = array[i];
			if (array3 == null)
			{
				continue;
			}
			T[] array4 = new T[array3.Length];
			for (int j = 0; j < array3.Length; j++)
			{
				if (array3[j] != null)
				{
					Bag = array3[j];
					T val = new T();
					val.Read(this);
					array4[j] = val;
				}
			}
			array2[i] = array4;
		}
		Bag = bag;
		return array2;
	}

	protected override bool BeginNode(string id)
	{
		if (Bag != null)
		{
			DataBag2 bag = Bag.GetBag(new JenkHash(id));
			if (bag != null)
			{
				BagStack.Push(Bag);
				Bag = bag;
				return true;
			}
		}
		return false;
	}

	protected override void EndNode(string id)
	{
		if (BagStack.Count > 0)
		{
			Bag = BagStack.Pop();
		}
		else
		{
			Bag = null;
		}
	}
}
