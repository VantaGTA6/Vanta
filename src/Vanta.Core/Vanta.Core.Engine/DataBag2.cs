using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[TypeConverter(typeof(ExpandableObjectConverter))]
public class DataBag2 : ICustomTypeDescriptor
{
	public object Owner;

	public DataSchemaClass Class;

	public byte[] Data;

	public int Offset;

	public Dictionary<uint, object> Objects;

	public DataBag2ValueRef[] AllValues
	{
		get
		{
			if (Class?.Fields == null)
			{
				return null;
			}
			DataSchemaField[] fields = Class.Fields;
			DataBag2ValueRef[] array = new DataBag2ValueRef[fields.Length];
			for (int i = 0; i < fields.Length; i++)
			{
				DataSchemaField dataSchemaField = fields[i];
				object value = Get(dataSchemaField.Name);
				array[i] = new DataBag2ValueRef(dataSchemaField, value);
			}
			return array;
		}
	}

	public DataBag2(DataSchemaClass cls)
	{
		Class = cls;
		Data = ((cls.DataSize != 0) ? new byte[cls.DataSize] : null);
		Offset = 0;
	}

	public DataBag2(DataSchemaClass cls, byte[] data, int offset)
	{
		Class = cls;
		Data = data;
		Offset = offset;
	}

	public int GetOffset(JenkHash f)
	{
		if (Class.FieldsLookup.TryGetValue(f, out var value))
		{
			return Offset + value.Offset;
		}
		return -1;
	}

	public object Get(string f)
	{
		return Get(JenkHash.GenHash(f));
	}

	public object Get(JenkHash f)
	{
		DataSchemaField field = Class.GetField(f);
		if (field == null)
		{
			return null;
		}
		switch (field.DataType)
		{
		case DataBagValueType.Float:
			return GetFloat(f);
		case DataBagValueType.Float2:
			return GetFloat2(f);
		case DataBagValueType.Float3:
			return GetFloat3(f);
		case DataBagValueType.Float4:
			return GetFloat4(f);
		case DataBagValueType.Float3x4:
			return GetFloat3x4(f);
		case DataBagValueType.Float4x4:
			return GetFloat4x4(f);
		case DataBagValueType.UInt8:
			return GetUInt8(f);
		case DataBagValueType.UInt16:
			return GetUInt16(f);
		case DataBagValueType.UInt32:
			return GetUInt32(f);
		case DataBagValueType.UInt64:
			return GetUInt64(f);
		case DataBagValueType.Int8:
			return GetInt8(f);
		case DataBagValueType.Int16:
			return GetInt16(f);
		case DataBagValueType.Int32:
			return GetInt32(f);
		case DataBagValueType.Int64:
			return GetInt64(f);
		case DataBagValueType.Double:
			return GetDouble(f);
		case DataBagValueType.Enum8:
			return GetUInt8(f);
		case DataBagValueType.Enum16:
			return GetUInt16(f);
		case DataBagValueType.Enum32:
			return GetUInt32(f);
		case DataBagValueType.Flags32:
			return GetUInt32(f);
		case DataBagValueType.Boolean:
			return GetBoolean(f);
		case DataBagValueType.Hash:
			return GetHash(f);
		case DataBagValueType.FnvHash:
			return GetFnvHash(f);
		case DataBagValueType.Char:
			return GetChar(f);
		case DataBagValueType.Array:
			if (field.ArraySize != 0)
			{
				switch (field.ArrayType)
				{
				case DataBagValueType.Boolean:
					return GetEmbeddedArray<bool>(field.Name);
				case DataBagValueType.UInt8:
					return GetEmbeddedArray<byte>(field.Name);
				case DataBagValueType.UInt16:
					return GetEmbeddedArray<ushort>(field.Name);
				case DataBagValueType.UInt32:
					return GetEmbeddedArray<uint>(field.Name);
				case DataBagValueType.UInt64:
					return GetEmbeddedArray<ulong>(field.Name);
				case DataBagValueType.Int8:
					return GetEmbeddedArray<sbyte>(field.Name);
				case DataBagValueType.Int16:
					return GetEmbeddedArray<short>(field.Name);
				case DataBagValueType.Int32:
					return GetEmbeddedArray<int>(field.Name);
				case DataBagValueType.Int64:
					return GetEmbeddedArray<long>(field.Name);
				case DataBagValueType.Enum8:
					return GetEmbeddedArray<byte>(field.Name);
				case DataBagValueType.Enum16:
					return GetEmbeddedArray<ushort>(field.Name);
				case DataBagValueType.Enum32:
					return GetEmbeddedArray<uint>(field.Name);
				case DataBagValueType.Flags32:
					return GetEmbeddedArray<uint>(field.Name);
				case DataBagValueType.Float:
					return GetEmbeddedArray<float>(field.Name);
				case DataBagValueType.Float2:
					return GetEmbeddedArray<Vector2>(field.Name);
				case DataBagValueType.Float3:
					return GetEmbeddedArray<Vector3>(field.Name);
				case DataBagValueType.Float4:
					return GetEmbeddedArray<Vector4>(field.Name);
				case DataBagValueType.Hash:
					return GetEmbeddedArray<JenkHash>(field.Name);
				case DataBagValueType.FnvHash:
					return GetEmbeddedArray<FnvHash>(field.Name);
				case DataBagValueType.Char:
					return Encoding.ASCII.GetString(GetEmbeddedArray<byte>(field.Name)).Replace("\0", "");
				}
				object obj = GetObject(f);
				if (obj != null)
				{
					return obj;
				}
			}
			else
			{
				object obj2 = GetObject(f);
				if (obj2 != null)
				{
					return obj2;
				}
			}
			return null;
		default:
			return GetObject(f);
		}
	}

	public T Get<T>(string f) where T : class
	{
		return Get<T>(JenkHash.GenHash(f));
	}

	public T Get<T>(JenkHash f) where T : class
	{
		return Get(f) as T;
	}

	public T GetStruct<T>(string f) where T : unmanaged
	{
		return GetStruct<T>(JenkHash.GenHash(f));
	}

	public T GetStruct<T>(JenkHash f) where T : unmanaged
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return default;
		}
		return BufferUtil.ReadStruct<T>(Data, offset);
	}

	public float GetFloat(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0f;
		}
		return BufferUtil.ReadSingle(Data, offset);
	}

	public Vector2 GetFloat2(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return Vector2.Zero;
		}
		return BufferUtil.ReadVector2(Data, offset);
	}

	public Vector3 GetFloat3(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return Vector3.Zero;
		}
		return BufferUtil.ReadVector3(Data, offset);
	}

	public Vector4 GetFloat4(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return Vector4.Zero;
		}
		return BufferUtil.ReadVector4(Data, offset);
	}

	public Matrix3x4 GetFloat3x4(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return default;
		}
		return BufferUtil.ReadMatrix3x4(Data, offset);
	}

	public Matrix4x4 GetFloat4x4(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return default;
		}
		return BufferUtil.ReadMatrix4x4(Data, offset);
	}

	public byte GetUInt8(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0;
		}
		return Data[offset];
	}

	public ushort GetUInt16(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0;
		}
		return BufferUtil.ReadUshort(Data, offset);
	}

	public uint GetUInt32(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0u;
		}
		return BufferUtil.ReadUint(Data, offset);
	}

	public ulong GetUInt64(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0uL;
		}
		return BufferUtil.ReadUlong(Data, offset);
	}

	public sbyte GetInt8(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0;
		}
		return (sbyte)Data[offset];
	}

	public short GetInt16(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0;
		}
		return BufferUtil.ReadShort(Data, offset);
	}

	public int GetInt32(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0;
		}
		return BufferUtil.ReadInt(Data, offset);
	}

	public long GetInt64(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0L;
		}
		return BufferUtil.ReadLong(Data, offset);
	}

	public double GetDouble(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0.0;
		}
		return BufferUtil.ReadDouble(Data, offset);
	}

	public bool GetBoolean(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return false;
		}
		return Data[offset] == 1;
	}

	public JenkHash GetHash(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0u;
		}
		return BufferUtil.ReadUint(Data, offset);
	}

	public JenkHash GetHashKey(JenkHash f)
	{
		string text = GetString(f)?.ToLowerInvariant();
		if (string.IsNullOrEmpty(text))
		{
			return GetHash(f);
		}
		JenkIndex.Ensure(text, "DataBag");
		return new JenkHash(text);
	}

	public FnvHash GetFnvHash(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return 0uL;
		}
		return BufferUtil.ReadUlong(Data, offset);
	}

	public char GetChar(JenkHash f)
	{
		int offset = GetOffset(f);
		if (offset < 0)
		{
			return '\0';
		}
		return (char)Data[offset];
	}

	public string GetString(JenkHash f)
	{
		if (Objects != null && Objects.TryGetValue(f, out var value))
		{
			return value as string;
		}
		if (Class.FieldsLookup.TryGetValue(f, out var value2))
		{
			switch (value2.DataType)
			{
			case DataBagValueType.Enum8:
				return FormatEnumValue(value2, GetInt8(f), Class.Schema);
			case DataBagValueType.Enum16:
				return FormatEnumValue(value2, GetInt16(f), Class.Schema);
			case DataBagValueType.Enum32:
				return FormatEnumValue(value2, GetInt32(f), Class.Schema);
			case DataBagValueType.Flags32:
				return FormatEnumValue(value2, GetInt32(f), Class.Schema);
			}
		}
		return null;
	}

	public T[] GetArray<T>(JenkHash f)
	{
		if (Objects != null && Objects.TryGetValue(f, out var value))
		{
			return value as T[];
		}
		return null;
	}

	public T[] GetEmbeddedArray<T>(JenkHash f) where T : unmanaged
	{
		if (Class.FieldsLookup.TryGetValue(f, out var value) && value.DataType == DataBagValueType.Array && value.ArraySize != 0)
		{
			return BufferUtil.ReadArray<T>(Data, Offset + value.Offset, (int)value.ArraySize);
		}
		return null;
	}

	public object GetObject(JenkHash f)
	{
		if (Objects != null && Objects.TryGetValue(f, out var value))
		{
			return value;
		}
		return null;
	}

	public DataBag2 GetBag(JenkHash f)
	{
		if (Objects != null && Objects.TryGetValue(f, out var value))
		{
			return value as DataBag2;
		}
		return null;
	}

	public DataBag2[] GetBags(JenkHash f)
	{
		if (Objects != null && Objects.TryGetValue(f, out var value))
		{
			return value as DataBag2[];
		}
		return null;
	}

	public T GetEnum<T>(JenkHash f) where T : struct
	{
		T result = default;
		int num = 0;
		if (Class.FieldsLookup.TryGetValue(f, out var value))
		{
			switch (value.DataType)
			{
			case DataBagValueType.Enum8:
				num = GetInt8(f);
				break;
			case DataBagValueType.Enum16:
				num = GetInt16(f);
				break;
			case DataBagValueType.Enum32:
				num = GetInt32(f);
				break;
			case DataBagValueType.Flags32:
				num = GetInt32(f);
				break;
			case DataBagValueType.String:
			{
				string text = GetString(f);
				if (!string.IsNullOrEmpty(text))
				{
					if (!text.Contains(","))
					{
						text = text.Replace(" ", ", ");
					}
					Enum.TryParse<T>(text, out result);
				}
				return result;
			}
			}
		}
		try
		{
			result = (T)(object)num;
			return result;
		}
		catch
		{
		}
		return result;
	}

	public BaseValue GetValue(JenkHash f)
	{
		DataSchemaField field = Class.GetField(f);
		if (field == null)
		{
			return default;
		}
		return GetValue(f, field.DataType);
	}

	public BaseValue GetValue(JenkHash f, DataBagValueType dataType)
	{
		return dataType switch
		{
			DataBagValueType.Float => new BaseValue(GetFloat(f)), 
			DataBagValueType.Float2 => new BaseValue(GetFloat2(f)), 
			DataBagValueType.Float3 => new BaseValue(GetFloat3(f)), 
			DataBagValueType.Float4 => new BaseValue(GetFloat4(f)), 
			DataBagValueType.Float3x4 => default, 
			DataBagValueType.Float4x4 => default, 
			DataBagValueType.UInt8 => new BaseValue(GetUInt8(f)), 
			DataBagValueType.UInt16 => new BaseValue(GetUInt16(f)), 
			DataBagValueType.UInt32 => new BaseValue(GetUInt32(f)), 
			DataBagValueType.UInt64 => default, 
			DataBagValueType.Int8 => new BaseValue(GetInt8(f)), 
			DataBagValueType.Int16 => new BaseValue(GetInt16(f)), 
			DataBagValueType.Int32 => new BaseValue(GetInt32(f)), 
			DataBagValueType.Int64 => new BaseValue(GetInt64(f)), 
			DataBagValueType.Double => default, 
			DataBagValueType.String => new BaseValue(GetString(f)), 
			DataBagValueType.Boolean => new BaseValue(GetBoolean(f)), 
			DataBagValueType.Hash => new BaseValue(GetHash(f).ToString()), 
			DataBagValueType.Char => default, 
			DataBagValueType.FnvHash => new BaseValue(GetFnvHash(f).ToString()), 
			DataBagValueType.Enum8 => default, 
			DataBagValueType.Enum16 => default, 
			DataBagValueType.Enum32 => default, 
			DataBagValueType.Flags32 => default, 
			DataBagValueType.Array => default, 
			DataBagValueType.Object => default, 
			DataBagValueType.Struct => default, 
			DataBagValueType.Lookup => default, 
			_ => default, 
		};
	}

	public BaseValue GetValueEnum<T>(JenkHash f) where T : struct
	{
		DataSchemaField field = Class.GetField(f);
		if (field == null)
		{
			return default;
		}
		return GetValueEnum<T>(f, field.DataType);
	}

	public BaseValue GetValueEnum<T>(JenkHash f, DataBagValueType dataType) where T : struct
	{
		T val = default;
		switch (dataType)
		{
		case DataBagValueType.Enum8:
			val = (T)Enum.ToObject(typeof(T), GetUInt8(f));
			break;
		case DataBagValueType.Enum16:
			val = (T)Enum.ToObject(typeof(T), GetUInt16(f));
			break;
		case DataBagValueType.Enum32:
			val = (T)Enum.ToObject(typeof(T), GetUInt32(f));
			break;
		case DataBagValueType.Flags32:
			val = (T)Enum.ToObject(typeof(T), GetUInt32(f));
			break;
		default:
			return default;
		}
		return new BaseValue(val.ToString());
	}

	public void Set(string f, object o)
	{
		Set(JenkHash.GenHash(f), o);
	}

	public void Set(JenkHash f, object o)
	{
		DataSchemaField field = Class.GetField(f);
		if (field == null)
		{
			return;
		}
		switch (field.DataType)
		{
		case DataBagValueType.Float:
			SetFloat(f, (float)o);
			break;
		case DataBagValueType.Float2:
			SetFloat2(f, (Vector2)o);
			break;
		case DataBagValueType.Float3:
			SetFloat3(f, (Vector3)o);
			break;
		case DataBagValueType.Float4:
			SetFloat4(f, (Vector4)o);
			break;
		case DataBagValueType.Float3x4:
			SetFloat3x4(f, (Matrix3x4)o);
			break;
		case DataBagValueType.Float4x4:
			SetFloat4x4(f, (Matrix4x4)o);
			break;
		case DataBagValueType.UInt8:
			SetUInt8(f, (byte)o);
			break;
		case DataBagValueType.UInt16:
			SetUInt16(f, (ushort)o);
			break;
		case DataBagValueType.UInt32:
			SetUInt32(f, (uint)o);
			break;
		case DataBagValueType.UInt64:
			SetUInt64(f, (ulong)o);
			break;
		case DataBagValueType.Int8:
			SetInt8(f, (sbyte)o);
			break;
		case DataBagValueType.Int16:
			SetInt16(f, (short)o);
			break;
		case DataBagValueType.Int32:
			SetInt32(f, (int)o);
			break;
		case DataBagValueType.Int64:
			SetInt64(f, (long)o);
			break;
		case DataBagValueType.Double:
			SetDouble(f, (double)o);
			break;
		case DataBagValueType.Enum8:
			SetUInt8(f, (byte)o);
			break;
		case DataBagValueType.Enum16:
			SetUInt16(f, (ushort)o);
			break;
		case DataBagValueType.Enum32:
			SetUInt32(f, (uint)o);
			break;
		case DataBagValueType.Flags32:
			SetUInt32(f, (uint)o);
			break;
		case DataBagValueType.Boolean:
			SetBoolean(f, (bool)o);
			break;
		case DataBagValueType.Hash:
			SetHash(f, (JenkHash)o);
			break;
		case DataBagValueType.FnvHash:
			SetFnvHash(f, (FnvHash)o);
			break;
		case DataBagValueType.Char:
			SetChar(f, (char)o);
			break;
		case DataBagValueType.Array:
			if (field.ArraySize != 0)
			{
				switch (field.ArrayType)
				{
				case DataBagValueType.Boolean:
					SetEmbeddedArray(field.Name, o as bool[]);
					break;
				case DataBagValueType.UInt8:
					SetEmbeddedArray(field.Name, o as byte[]);
					break;
				case DataBagValueType.UInt16:
					SetEmbeddedArray(field.Name, o as ushort[]);
					break;
				case DataBagValueType.UInt32:
					SetEmbeddedArray(field.Name, o as uint[]);
					break;
				case DataBagValueType.UInt64:
					SetEmbeddedArray(field.Name, o as ulong[]);
					break;
				case DataBagValueType.Int8:
					SetEmbeddedArray(field.Name, o as sbyte[]);
					break;
				case DataBagValueType.Int16:
					SetEmbeddedArray(field.Name, o as short[]);
					break;
				case DataBagValueType.Int32:
					SetEmbeddedArray(field.Name, o as int[]);
					break;
				case DataBagValueType.Int64:
					SetEmbeddedArray(field.Name, o as long[]);
					break;
				case DataBagValueType.Enum8:
					SetEmbeddedArray(field.Name, o as byte[]);
					break;
				case DataBagValueType.Enum16:
					SetEmbeddedArray(field.Name, o as ushort[]);
					break;
				case DataBagValueType.Enum32:
					SetEmbeddedArray(field.Name, o as uint[]);
					break;
				case DataBagValueType.Flags32:
					SetEmbeddedArray(field.Name, o as uint[]);
					break;
				case DataBagValueType.Float:
					SetEmbeddedArray(field.Name, o as float[]);
					break;
				case DataBagValueType.Float2:
					SetEmbeddedArray(field.Name, o as Vector2[]);
					break;
				case DataBagValueType.Float3:
					SetEmbeddedArray(field.Name, o as Vector3[]);
					break;
				case DataBagValueType.Float4:
					SetEmbeddedArray(field.Name, o as Vector4[]);
					break;
				case DataBagValueType.Hash:
					SetEmbeddedArray(field.Name, o as JenkHash[]);
					break;
				case DataBagValueType.FnvHash:
					SetEmbeddedArray(field.Name, o as FnvHash[]);
					break;
				case DataBagValueType.Char:
					SetEmbeddedArray(field.Name, Encoding.ASCII.GetBytes((o as string) + "\0"));
					break;
				default:
					SetObject(f, o);
					break;
				}
			}
			else
			{
				SetObject(f, o);
			}
			break;
		default:
			SetObject(f, o);
			break;
		}
	}

	public void SetStruct<T>(string f, T v) where T : unmanaged
	{
		SetStruct(JenkHash.GenHash(f), ref v);
	}

	public void SetStruct<T>(JenkHash f, ref T v) where T : unmanaged
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteStruct(Data, offset, ref v);
		}
	}

	public void SetFloat(JenkHash f, float v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteSingle(Data, offset, v);
		}
	}

	public void SetFloat2(JenkHash f, Vector2 v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteVector2(Data, offset, ref v);
		}
	}

	public void SetFloat3(JenkHash f, Vector3 v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteVector3(Data, offset, ref v);
		}
	}

	public void SetFloat4(JenkHash f, Vector4 v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteVector4(Data, offset, ref v);
		}
	}

	public void SetFloat3x4(JenkHash f, Matrix3x4 v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteMatrix3x4(Data, offset, ref v);
		}
	}

	public void SetFloat4x4(JenkHash f, Matrix4x4 v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteMatrix4x4(Data, offset, ref v);
		}
	}

	public void SetUInt8(JenkHash f, byte v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			Data[offset] = v;
		}
	}

	public void SetUInt16(JenkHash f, ushort v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteUshort(Data, offset, v);
		}
	}

	public void SetUInt32(JenkHash f, uint v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteUint(Data, offset, v);
		}
	}

	public void SetUInt64(JenkHash f, ulong v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteUlong(Data, offset, v);
		}
	}

	public void SetInt8(JenkHash f, sbyte v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			Data[offset] = (byte)v;
		}
	}

	public void SetInt16(JenkHash f, short v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteShort(Data, offset, v);
		}
	}

	public void SetInt32(JenkHash f, int v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteInt(Data, offset, v);
		}
	}

	public void SetInt64(JenkHash f, long v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteLong(Data, offset, v);
		}
	}

	public void SetDouble(JenkHash f, double v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteDouble(Data, offset, v);
		}
	}

	public void SetBoolean(JenkHash f, bool v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			Data[offset] = (v ? ((byte)1) : ((byte)0));
		}
	}

	public void SetHash(JenkHash f, JenkHash v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteUint(Data, offset, v);
		}
	}

	public void SetFnvHash(JenkHash f, FnvHash v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			BufferUtil.WriteUlong(Data, offset, v);
		}
	}

	public void SetChar(JenkHash f, char v)
	{
		int offset = GetOffset(f);
		if (offset >= 0)
		{
			Data[offset] = (byte)v;
		}
	}

	public void SetString(JenkHash f, string v)
	{
		if (Objects == null)
		{
			Objects = new Dictionary<uint, object>();
		}
		Objects[f] = v;
	}

	public void SetArray<T>(JenkHash f, T[] v)
	{
		if (Objects == null)
		{
			Objects = new Dictionary<uint, object>();
		}
		Objects[f] = v;
	}

	public void SetEmbeddedArray<T>(JenkHash f, T[] v) where T : unmanaged
	{
		if (v != null && Class.FieldsLookup.TryGetValue(f, out var value) && value.DataType == DataBagValueType.Array && value.ArraySize != 0 && value.ArraySize >= v.Length)
		{
			BufferUtil.WriteArray(Data, Offset + value.Offset, v);
		}
	}

	public void SetObject(JenkHash f, object v)
	{
		if (Objects == null)
		{
			Objects = new Dictionary<uint, object>();
		}
		Objects[f] = v;
	}

	public void SetValue(JenkHash f, in BaseValue v)
	{
		DataSchemaField field = Class.GetField(f);
		if (field != null)
		{
			SetValue(f, field.DataType, in v);
		}
	}

	public void SetValue(JenkHash f, DataBagValueType dataType, in BaseValue v)
	{
		switch (dataType)
		{
		case DataBagValueType.Float:
			SetFloat(f, v.Float);
			break;
		case DataBagValueType.Float2:
			SetFloat2(f, v.Vec2);
			break;
		case DataBagValueType.Float3:
			SetFloat3(f, v.Vec3);
			break;
		case DataBagValueType.Float4:
			SetFloat4(f, v.Vec4);
			break;
		case DataBagValueType.UInt8:
			SetUInt8(f, v.Byte);
			break;
		case DataBagValueType.UInt16:
			SetUInt16(f, v.UShort);
			break;
		case DataBagValueType.UInt32:
			SetUInt32(f, v.UInt);
			break;
		case DataBagValueType.Int8:
			SetInt8(f, v.SByte);
			break;
		case DataBagValueType.Int16:
			SetInt16(f, v.Short);
			break;
		case DataBagValueType.Int32:
			SetInt32(f, v.Int);
			break;
		case DataBagValueType.Int64:
			SetInt64(f, v.Long);
			break;
		case DataBagValueType.String:
			SetString(f, v.String);
			break;
		case DataBagValueType.Boolean:
			SetBoolean(f, v.Bool);
			break;
		case DataBagValueType.Hash:
			SetHash(f, new JenkHash(v.String));
			break;
		case DataBagValueType.FnvHash:
			SetFnvHash(f, new FnvHash(v.String));
			break;
		case DataBagValueType.Float3x4:
		case DataBagValueType.Float4x4:
		case DataBagValueType.UInt64:
		case DataBagValueType.Double:
		case DataBagValueType.Array:
		case DataBagValueType.Object:
		case DataBagValueType.Struct:
		case DataBagValueType.Enum8:
		case DataBagValueType.Enum16:
		case DataBagValueType.Enum32:
		case DataBagValueType.Flags32:
		case DataBagValueType.Char:
		case DataBagValueType.Lookup:
			break;
		}
	}

	public void SetValueEnum<T>(JenkHash f, in BaseValue v) where T : struct
	{
		DataSchemaField field = Class.GetField(f);
		if (field != null)
		{
			SetValueEnum<T>(f, field.DataType, in v);
		}
	}

	public void SetValueEnum<T>(JenkHash f, DataBagValueType dataType, in BaseValue v) where T : struct
	{
		Enum.TryParse<T>(v.String, out var result);
		switch (dataType)
		{
		case DataBagValueType.Enum8:
			SetUInt8(f, (byte)(object)result);
			break;
		case DataBagValueType.Enum16:
			SetUInt16(f, (ushort)(object)result);
			break;
		case DataBagValueType.Enum32:
			SetUInt32(f, (uint)(object)result);
			break;
		case DataBagValueType.Flags32:
			SetUInt32(f, (uint)(object)result);
			break;
		}
	}

	public string ToXml()
	{
		StringBuilder stringBuilder = new StringBuilder();
		stringBuilder.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
		string name = Class?.Name.ToString() ?? "MetaData";
		Xml.OpenTag(stringBuilder, 0, name);
		ToXml(stringBuilder, 1);
		Xml.CloseTag(stringBuilder, 0, name);
		return stringBuilder.ToString();
	}

	public void ToXml(StringBuilder sb, int indent)
	{
		DataSchemaField[] array = Class?.Fields;
		if (array == null)
		{
			return;
		}
		foreach (DataSchemaField dataSchemaField in array)
		{
			if (dataSchemaField.IsAttribute)
			{
				continue;
			}
			JenkHash name = dataSchemaField.Name;
			string text = name.ToString();
			switch (dataSchemaField.DataType)
			{
			default:
				Xml.ValueTag(sb, indent, text, Get(name)?.ToString() ?? "");
				break;
			case DataBagValueType.Float:
				Xml.ValueTag(sb, indent, text, FloatUtil.ToString(GetFloat(name)));
				break;
			case DataBagValueType.Float2:
				Xml.SelfClosingTag(sb, indent, text + " " + FloatUtil.GetVector2XmlString(GetFloat2(name)));
				break;
			case DataBagValueType.Float3:
				Xml.SelfClosingTag(sb, indent, text + " " + FloatUtil.GetVector3XmlString(GetFloat3(name)));
				break;
			case DataBagValueType.Float4:
				Xml.SelfClosingTag(sb, indent, text + " " + FloatUtil.GetVector4XmlString(GetFloat4(name)));
				break;
			case DataBagValueType.Float3x4:
				Xml.WriteRawArray(sb, indent, text, GetFloat3x4(name).ToArray(), FloatUtil.ToString, 4);
				break;
			case DataBagValueType.Float4x4:
				Xml.WriteRawArray(sb, indent, text, GetFloat4x4(name).ToArray(), FloatUtil.ToString, 4);
				break;
			case DataBagValueType.UInt8:
				Xml.ValueTag(sb, indent, text, GetUInt8(name).ToString());
				break;
			case DataBagValueType.UInt16:
				Xml.ValueTag(sb, indent, text, GetUInt16(name).ToString());
				break;
			case DataBagValueType.UInt32:
				Xml.ValueTag(sb, indent, text, GetUInt32(name).ToString());
				break;
			case DataBagValueType.UInt64:
				Xml.ValueTag(sb, indent, text, Xml.FormatHexULong(GetUInt64(name)));
				break;
			case DataBagValueType.Int8:
				Xml.ValueTag(sb, indent, text, GetInt8(name).ToString());
				break;
			case DataBagValueType.Int16:
				Xml.ValueTag(sb, indent, text, GetInt16(name).ToString());
				break;
			case DataBagValueType.Int32:
				Xml.ValueTag(sb, indent, text, GetInt32(name).ToString());
				break;
			case DataBagValueType.Int64:
				Xml.ValueTag(sb, indent, text, GetInt64(name).ToString());
				break;
			case DataBagValueType.Enum8:
				Xml.StringTag(sb, indent, text, FormatEnumValue(dataSchemaField, GetInt8(name), Class.Schema));
				break;
			case DataBagValueType.Enum16:
				Xml.StringTag(sb, indent, text, FormatEnumValue(dataSchemaField, GetInt16(name), Class.Schema));
				break;
			case DataBagValueType.Enum32:
				Xml.StringTag(sb, indent, text, FormatEnumValue(dataSchemaField, GetInt32(name), Class.Schema));
				break;
			case DataBagValueType.Flags32:
				Xml.StringTag(sb, indent, text, FormatEnumValue(dataSchemaField, GetUInt32(name), Class.Schema));
				break;
			case DataBagValueType.Double:
				Xml.ValueTag(sb, indent, text, GetDouble(name).ToString(CultureInfo.InvariantCulture));
				break;
			case DataBagValueType.Boolean:
				Xml.ValueTag(sb, indent, text, GetBoolean(name).ToString());
				break;
			case DataBagValueType.Hash:
				Xml.StringTag(sb, indent, text, GetHash(name).ToString());
				break;
			case DataBagValueType.FnvHash:
				Xml.StringTag(sb, indent, text, GetFnvHash(name).ToString());
				break;
			case DataBagValueType.Char:
				Xml.ValueTag(sb, indent, text, GetChar(name).ToString());
				break;
			case DataBagValueType.String:
				Xml.StringTag(sb, indent, text, Xml.Escape(GetString(name)));
				break;
			case DataBagValueType.Array:
			{
				if (dataSchemaField.ArraySize != 0)
				{
					switch (dataSchemaField.ArrayType)
					{
					case DataBagValueType.Float:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<float>(dataSchemaField.Name), FloatUtil.ToString);
						break;
					case DataBagValueType.Float2:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<Vector2>(dataSchemaField.Name), Xml.FormatVector2, 1);
						break;
					case DataBagValueType.Float3:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<Vector3>(dataSchemaField.Name), Xml.FormatVector3, 1);
						break;
					case DataBagValueType.Float4:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<Vector4>(dataSchemaField.Name), Xml.FormatVector4, 1);
						break;
					case DataBagValueType.UInt8:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<byte>(dataSchemaField.Name), null, 16);
						break;
					case DataBagValueType.UInt16:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<ushort>(dataSchemaField.Name));
						break;
					case DataBagValueType.UInt32:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<uint>(dataSchemaField.Name));
						break;
					case DataBagValueType.UInt64:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<ulong>(dataSchemaField.Name), Xml.FormatHexULong, 1);
						break;
					case DataBagValueType.Int8:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<sbyte>(dataSchemaField.Name), null, 16);
						break;
					case DataBagValueType.Int16:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<short>(dataSchemaField.Name));
						break;
					case DataBagValueType.Int32:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<int>(dataSchemaField.Name));
						break;
					case DataBagValueType.Int64:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<long>(dataSchemaField.Name), null, 1);
						break;
					case DataBagValueType.Enum8:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<byte>(dataSchemaField.Name), null, 16);
						break;
					case DataBagValueType.Enum16:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<ushort>(dataSchemaField.Name));
						break;
					case DataBagValueType.Enum32:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<uint>(dataSchemaField.Name));
						break;
					case DataBagValueType.Flags32:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<uint>(dataSchemaField.Name));
						break;
					case DataBagValueType.Boolean:
						Xml.WriteRawArray(sb, indent, text, GetEmbeddedArray<byte>(dataSchemaField.Name), null, 16);
						break;
					case DataBagValueType.Hash:
						Xml.WriteHashItemArray(sb, indent, text, GetEmbeddedArray<JenkHash>(dataSchemaField.Name));
						break;
					case DataBagValueType.Char:
						Xml.StringTag(sb, indent, text, Encoding.ASCII.GetString(GetEmbeddedArray<byte>(dataSchemaField.Name)).Replace("\0", ""));
						break;
					case DataBagValueType.Object:
					case DataBagValueType.Struct:
						if (GetObject(name) is DataBag2[] array8 && array8.Length != 0)
						{
							bool flag2 = (uint)dataSchemaField.TypeName != 0;
							string text9 = (flag2 ? (" itemType=\"" + dataSchemaField.TypeName.ToString() + "\"") : "");
							Xml.OpenTag(sb, indent, text + text9);
							foreach (DataBag2 dataBag6 in array8)
							{
								if (dataBag6 != null)
								{
									string text10 = (flag2 ? "" : (" type=\"" + dataBag6.Class?.Name.ToString() + "\""));
									Xml.OpenTag(sb, indent + 1, "Item" + text10);
									dataBag6.ToXml(sb, indent + 2);
									Xml.CloseTag(sb, indent + 1, "Item");
								}
								else
								{
									Xml.SelfClosingTag(sb, indent + 1, "Item");
								}
							}
							Xml.CloseTag(sb, indent, text);
						}
						else
						{
							Xml.SelfClosingTag(sb, indent, text);
						}
						break;
					case DataBagValueType.Array:
						if ((uint)dataSchemaField.TypeName == 25)
						{
							if (GetObject(name) is JenkHash[][] array9 && array9.Length != 0)
							{
								string text11 = " itemType=\"Hash\"";
								Xml.OpenTag(sb, indent, text + text11);
								foreach (JenkHash[] array10 in array9)
								{
									if (array10 != null && array10.Length != 0)
									{
										Xml.OpenTag(sb, indent + 1, "Item");
										for (int num5 = 0; num5 < array10.Length; num5++)
										{
											JenkHash jenkHash = array10[num5];
											Xml.StringTag(sb, indent + 2, "Item", jenkHash.ToString());
										}
										Xml.CloseTag(sb, indent + 1, "Item");
									}
									else
									{
										Xml.SelfClosingTag(sb, indent + 1, "Item");
									}
								}
								Xml.CloseTag(sb, indent, text);
							}
							else
							{
								Xml.SelfClosingTag(sb, indent, text);
							}
						}
						else if (GetObject(name) is DataBag2[][] array11 && array11.Length != 0)
						{
							bool flag3 = (uint)dataSchemaField.TypeName != 0;
							string text12 = (flag3 ? (" itemType=\"" + dataSchemaField.TypeName.ToString() + "\"") : "");
							Xml.OpenTag(sb, indent, text + text12);
							foreach (DataBag2[] array12 in array11)
							{
								if (array12 != null && array12.Length != 0)
								{
									Xml.OpenTag(sb, indent + 1, "Item");
									foreach (DataBag2 dataBag7 in array12)
									{
										if (dataBag7 != null)
										{
											string text13 = (flag3 ? "" : (" type=\"" + dataBag7.Class?.Name.ToString() + "\""));
											Xml.OpenTag(sb, indent + 2, "Item" + text13);
											dataBag7.ToXml(sb, indent + 3);
											Xml.CloseTag(sb, indent + 2, "Item");
										}
										else
										{
											Xml.SelfClosingTag(sb, indent + 2, "Item");
										}
									}
									Xml.CloseTag(sb, indent + 1, "Item");
								}
								else
								{
									Xml.SelfClosingTag(sb, indent + 1, "Item");
								}
							}
							Xml.CloseTag(sb, indent, text);
						}
						else
						{
							Xml.SelfClosingTag(sb, indent, text);
						}
						break;
					case DataBagValueType.String:
					{
						string[] array6 = GetArray<string>(dataSchemaField.Name);
						if (array6 != null && array6.Length != 0)
						{
							Xml.OpenTag(sb, indent, text);
							string[] array7 = array6;
							foreach (string text8 in array7)
							{
								Xml.StringTag(sb, indent + 1, "Item", text8);
							}
							Xml.CloseTag(sb, indent, text);
						}
						else
						{
							Xml.SelfClosingTag(sb, indent, text);
						}
						break;
					}
					default:
						Xml.SelfClosingTag(sb, indent, text);
						break;
					}
					break;
				}
				object obj3 = GetObject(name);
				if (obj3 != null)
				{
					if (obj3 is DataBag2[] array13 && array13.Length != 0)
					{
						bool flag4 = (uint)dataSchemaField.TypeName != 0;
						string text14 = (flag4 ? (" itemType=\"" + dataSchemaField.TypeName.ToString() + "\"") : "");
						Xml.OpenTag(sb, indent, text + text14);
						foreach (DataBag2 dataBag8 in array13)
						{
							if (dataBag8 != null)
							{
								string text15 = dataBag8.Class?.Name.ToString() ?? "";
								string text16 = ((!flag4 && !string.IsNullOrEmpty(text15) && text15 != "Item") ? (" type=\"" + text15 + "\"") : "");
								bool flag5 = false;
								string text17 = "";
								if ((dataBag8.Class?.Fields?.Length).GetValueOrDefault() > 0)
								{
									flag5 = true;
									DataSchemaField[] fields = dataBag8.Class.Fields;
									foreach (DataSchemaField dataSchemaField3 in fields)
									{
										if ((uint)dataSchemaField3.Name == 828747869)
										{
											continue;
										}
										if (!dataSchemaField3.IsAttribute)
										{
											flag5 = false;
											continue;
										}
										string value2 = "";
										JenkHash name3 = dataSchemaField3.Name;
										switch (dataSchemaField3.DataType)
										{
										case DataBagValueType.Float:
											value2 = FloatUtil.ToString(dataBag8.GetFloat(name3));
											break;
										case DataBagValueType.String:
											value2 = dataBag8.GetString(name3);
											break;
										case DataBagValueType.UInt32:
											value2 = dataBag8.GetUInt32(name3).ToString();
											break;
										case DataBagValueType.Boolean:
											value2 = dataBag8.GetBoolean(name3).ToString();
											break;
										}
										text17 += $" {name3}=\"{value2}\"";
									}
								}
								if (flag5)
								{
									Xml.SelfClosingTag(sb, indent + 1, "Item" + text16 + text17);
									continue;
								}
								Xml.OpenTag(sb, indent + 1, "Item" + text16 + text17);
								dataBag8.ToXml(sb, indent + 2);
								Xml.CloseTag(sb, indent + 1, "Item");
							}
							else
							{
								Xml.SelfClosingTag(sb, indent + 1, "Item");
							}
						}
						Xml.CloseTag(sb, indent, text);
					}
					else if (obj3 is JenkHash[] array14 && array14.Length != 0)
					{
						Xml.WriteHashItemArray(sb, indent, text, array14);
					}
					else if (obj3 is string[] array15 && array15.Length != 0)
					{
						Xml.WriteStringItemArray(sb, indent, text, array15);
					}
					else if (obj3 is byte[] array16 && array16.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array16, null, 16);
					}
					else if (obj3 is ushort[] array17 && array17.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array17);
					}
					else if (obj3 is uint[] array18 && array18.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array18);
					}
					else if (obj3 is ulong[] array19 && array19.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array19, Xml.FormatHexULong, 1);
					}
					else if (obj3 is float[] array20 && array20.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array20, FloatUtil.ToString);
					}
					else if (obj3 is Vector2[] array21 && array21.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array21, Xml.FormatVector2, 1);
					}
					else if (obj3 is Vector4[] array22 && array22.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array22, Xml.FormatVector4, 1);
					}
					else if (obj3 is bool[] array23 && array23.Length != 0)
					{
						Xml.WriteRawArray(sb, indent, text, array23);
					}
					else if (obj3 is KeyValuePair<string, DataBag2>[] array24 && array24.Length != 0)
					{
						string text18 = (((uint)dataSchemaField.TypeName != 0) ? (" itemType=\"" + dataSchemaField.TypeName.ToString() + "\"") : "");
						Xml.OpenTag(sb, indent, text + text18);
						for (int num9 = 0; num9 < array24.Length; num9++)
						{
							KeyValuePair<string, DataBag2> keyValuePair2 = array24[num9];
							if (keyValuePair2.Value != null)
							{
								Xml.OpenTag(sb, indent + 1, "Item key=\"" + keyValuePair2.Key + "\"");
								keyValuePair2.Value.ToXml(sb, indent + 2);
								Xml.CloseTag(sb, indent + 1, "Item");
							}
							else
							{
								Xml.StringTag(sb, indent + 1, "Item", Xml.Escape(keyValuePair2.Key));
							}
						}
						Xml.CloseTag(sb, indent, text);
					}
					else
					{
						if (obj3 is Array array25)
						{
							_ = array25.Length;
							_ = 0;
						}
						Xml.SelfClosingTag(sb, indent, text);
					}
				}
				else
				{
					Xml.SelfClosingTag(sb, indent, text);
					if (obj3 == null)
					{
					}
				}
				break;
			}
			case DataBagValueType.Object:
			{
				object obj2 = GetObject(name);
				if (dataSchemaField.IsLink)
				{
					Xml.OneLineTag(sb, indent, text, "[Link]");
				}
				else if (obj2 is byte[] array5 && array5.Length != 0)
				{
					Xml.WriteRawArray(sb, indent, text, array5, Xml.FormatHexByte, 32);
				}
				else if (obj2 is DataBag2 dataBag5)
				{
					int num4 = 0;
					bool flag = false;
					if (dataBag5.Class?.Fields != null)
					{
						DataSchemaField[] fields = dataBag5.Class.Fields;
						for (int k = 0; k < fields.Length && fields[k].IsAttribute; k++)
						{
							num4++;
						}
						flag = num4 == dataBag5.Class.Fields.Length;
					}
					string text6 = "";
					if (num4 > 0)
					{
						StringBuilder stringBuilder = new StringBuilder();
						for (int l = 0; l < num4; l++)
						{
							DataSchemaField dataSchemaField2 = dataBag5.Class.Fields[l];
							string value = "";
							JenkHash name2 = dataSchemaField2.Name;
							if ((uint)name2 != 828747869)
							{
								switch (dataSchemaField2.DataType)
								{
								case DataBagValueType.Float:
									value = FloatUtil.ToString(dataBag5.GetFloat(name2));
									break;
								case DataBagValueType.String:
									value = dataBag5.GetString(name2);
									break;
								case DataBagValueType.UInt32:
									value = dataBag5.GetUInt32(name2).ToString();
									break;
								case DataBagValueType.Boolean:
									value = dataBag5.GetBoolean(name2).ToString();
									break;
								}
								StringBuilder stringBuilder2 = stringBuilder;
								StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 2, stringBuilder2);
								handler.AppendLiteral(" ");
								handler.AppendFormatted(name2);
								handler.AppendLiteral("=\"");
								handler.AppendFormatted(value);
								handler.AppendLiteral("\"");
								stringBuilder2.Append(ref handler);
							}
						}
						text6 = stringBuilder.ToString();
					}
					if (flag)
					{
						Xml.SelfClosingTag(sb, indent, text + text6);
						break;
					}
					Xml.OpenTag(sb, indent, text + text6 + " type=\"" + dataBag5.Class?.Name.ToString() + "\"");
					dataBag5.ToXml(sb, indent + 1);
					Xml.CloseTag(sb, indent, text);
				}
				else if (obj2 is string text7)
				{
					Xml.StringTag(sb, indent, text, text7);
				}
				else if (obj2 is KeyValuePair<string, DataBag2> keyValuePair)
				{
					if (keyValuePair.Value != null)
					{
						Xml.OpenTag(sb, indent, text + " key=\"" + keyValuePair.Key + "\"");
						keyValuePair.Value.ToXml(sb, indent + 1);
						Xml.CloseTag(sb, indent, text);
					}
					else
					{
						Xml.StringTag(sb, indent, text, Xml.Escape(keyValuePair.Key));
					}
				}
				else
				{
					Xml.SelfClosingTag(sb, indent, text);
				}
				break;
			}
			case DataBagValueType.Struct:
				if (GetObject(name) is DataBag2 dataBag4)
				{
					Xml.OpenTag(sb, indent, text + " type=\"" + dataBag4.Class?.Name.ToString() + "\"");
					dataBag4.ToXml(sb, indent + 1);
					Xml.CloseTag(sb, indent, text);
				}
				else
				{
					Xml.SelfClosingTag(sb, indent, text);
				}
				break;
			case DataBagValueType.Lookup:
			{
				object obj = GetObject(name);
				if (obj is DataBag2[] array2)
				{
					Xml.OpenTag(sb, indent, text);
					foreach (DataBag2 dataBag in array2)
					{
						if (dataBag != null)
						{
							GetKeyValuePair(dataBag, Class.Schema, out var key, out var item);
							string text2 = " key=\"" + key + "\"";
							if (item != null)
							{
								string.IsNullOrEmpty(key);
								if (item is DataBag2 dataBag2)
								{
									string text3 = " type=\"" + dataBag2.Class?.Name.ToString() + "\"";
									if ((dataBag2.Class?.Fields?.Length).GetValueOrDefault() > 0)
									{
										Xml.OpenTag(sb, indent + 1, "Item" + text3 + text2);
										dataBag2.ToXml(sb, indent + 2);
										Xml.CloseTag(sb, indent + 1, "Item");
									}
									else
									{
										Xml.SelfClosingTag(sb, indent + 1, "Item" + text3 + text2);
									}
								}
								else if (item is DataBag2[] array3)
								{
									string text4 = " type=\"Array\" itemType=\"" + dataSchemaField.TypeName.ToString() + "\"";
									Xml.OpenTag(sb, indent + 1, "Item" + text2 + text4);
									DataBag2[] array4 = array3;
									foreach (DataBag2 dataBag3 in array4)
									{
										if ((dataBag3?.Class?.Fields?.Length).GetValueOrDefault() > 0)
										{
											Xml.OpenTag(sb, indent + 2, "Item");
											dataBag3.ToXml(sb, indent + 3);
											Xml.CloseTag(sb, indent + 2, "Item");
										}
										else
										{
											Xml.SelfClosingTag(sb, indent + 2, "Item");
										}
									}
									Xml.CloseTag(sb, indent + 1, "Item");
								}
								else if (item is ulong[] arr)
								{
									Xml.WriteRawArray(sb, indent + 1, "Item", arr, Xml.FormatHexULong, 1, " type=\"ULongs\"" + text2);
								}
								else if (item is string text5)
								{
									Xml.StringTag(sb, indent + 1, "Item", text5, " type=\"String\"" + text2);
								}
								else if (item is int num)
								{
									Xml.StringTag(sb, indent + 1, "Item", num.ToString(), " type=\"Int\"" + text2);
								}
								else if (item is uint num2)
								{
									Xml.StringTag(sb, indent + 1, "Item", num2.ToString(), " type=\"Uint\"" + text2);
								}
								else if (item is float num3)
								{
									Xml.StringTag(sb, indent + 1, "Item", FloatUtil.ToString(num3), " type=\"Float\"" + text2);
								}
								else if (item is Vector4 v)
								{
									Xml.SelfClosingTag(sb, indent + 1, "Item type=\"Float4\"" + text2 + " " + FloatUtil.GetVector4XmlString(v));
								}
							}
							else
							{
								Xml.SelfClosingTag(sb, indent + 1, "Item" + text2);
							}
						}
						else
						{
							Xml.SelfClosingTag(sb, indent + 1, "Item");
						}
					}
					Xml.CloseTag(sb, indent, text);
				}
				else
				{
					Xml.SelfClosingTag(sb, indent, text);
				}
				break;
			}
			}
		}
	}

	private static string FormatEnumValue(DataSchemaField f, long v, DataSchema schema)
	{
		DataSchemaEnum dataSchemaEnum = schema?.GetEnum(f.TypeName);
		if (dataSchemaEnum?.Values != null)
		{
			DataSchemaEnumValue[] values;
			if (f.DataType == DataBagValueType.Flags32)
			{
				StringBuilder stringBuilder = new StringBuilder();
				values = dataSchemaEnum.Values;
				foreach (DataSchemaEnumValue dataSchemaEnumValue in values)
				{
					int num = (int)dataSchemaEnumValue.Value;
					int num2 = 1 << num;
					if ((v & num2) > 0)
					{
						if (stringBuilder.Length > 0)
						{
							stringBuilder.Append(", ");
						}
						stringBuilder.Append(dataSchemaEnumValue.Name.ToString());
					}
				}
				return stringBuilder.ToString();
			}
			values = dataSchemaEnum.Values;
			foreach (DataSchemaEnumValue dataSchemaEnumValue2 in values)
			{
				if (dataSchemaEnumValue2.Value == v)
				{
					return dataSchemaEnumValue2.Name.ToString();
				}
			}
			uint num3 = (uint)v;
			values = dataSchemaEnum.Values;
			foreach (DataSchemaEnumValue dataSchemaEnumValue3 in values)
			{
				if (dataSchemaEnumValue3.Value == num3)
				{
					return dataSchemaEnumValue3.Name.ToString();
				}
			}
			return v.ToString();
		}
		if (v == 0L)
		{
			return "";
		}
		return "0x" + v.ToString("X").PadLeft(8, '0');
	}

	private static long ParseEnumValue(DataSchemaField f, string s, DataSchema schema)
	{
		long result = 0L;
		DataSchemaEnum dataSchemaEnum = schema?.GetEnum(f.TypeName);
		if (dataSchemaEnum?.Values != null)
		{
			if (f.DataType == DataBagValueType.Flags32)
			{
				string[] array = s.Split(',');
				for (int i = 0; i < array.Length; i++)
				{
					string text = array[i].Trim();
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					JenkHash jenkHash = new JenkHash(text);
					bool flag = false;
					DataSchemaEnumValue[] values = dataSchemaEnum.Values;
					foreach (DataSchemaEnumValue dataSchemaEnumValue in values)
					{
						if ((uint)dataSchemaEnumValue.Name == (uint)jenkHash)
						{
							result |= 1L << (int)dataSchemaEnumValue.Value;
							flag = true;
							break;
						}
					}
				}
			}
			else
			{
				JenkHash jenkHash2 = new JenkHash(s);
				bool flag2 = false;
				DataSchemaEnumValue[] values = dataSchemaEnum.Values;
				foreach (DataSchemaEnumValue dataSchemaEnumValue2 in values)
				{
					if ((uint)dataSchemaEnumValue2.Name == (uint)jenkHash2)
					{
						result = dataSchemaEnumValue2.Value;
						flag2 = true;
						break;
					}
				}
				if (!flag2)
				{
					long.TryParse(s, out result);
				}
			}
		}
		else
		{
			long.TryParse(s, out result);
		}
		return result;
	}

	private static void GetKeyValuePair(DataBag2 kvp, DataSchema schema, out string key, out object item)
	{
		DataSchemaClass dataSchemaClass = kvp.Class;
		JenkHash jenkHash = 104834034u;
		JenkHash jenkHash2 = 1620616462u;
		DataSchemaField dataSchemaField = dataSchemaClass?.GetField(jenkHash2);
		if (dataSchemaField == null)
		{
			jenkHash2 = 3917505287u;
			dataSchemaField = dataSchemaClass?.GetField(jenkHash2);
		}
		DataSchemaField dataSchemaField2 = dataSchemaClass?.GetField(jenkHash);
		if (dataSchemaField2 == null)
		{
			jenkHash = 3551748292u;
			dataSchemaField2 = dataSchemaClass?.GetField(jenkHash);
		}
		if (dataSchemaField != null)
		{
			switch (dataSchemaField.DataType)
			{
			case DataBagValueType.Hash:
				key = kvp.GetHash(jenkHash2).ToString();
				break;
			case DataBagValueType.String:
				key = kvp.GetString(jenkHash2);
				break;
			case DataBagValueType.Int16:
				key = kvp.GetInt16(jenkHash2).ToString();
				break;
			case DataBagValueType.UInt32:
				key = kvp.GetUInt32(jenkHash2).ToString();
				break;
			case DataBagValueType.Enum32:
				key = kvp.GetUInt32(jenkHash2).ToString();
				break;
			default:
				key = "";
				break;
			}
		}
		else
		{
			key = "";
		}
		if (dataSchemaField2 != null)
		{
			switch (dataSchemaField2.DataType)
			{
			case DataBagValueType.Hash:
				item = kvp.GetHash(jenkHash).ToString();
				break;
			case DataBagValueType.Object:
				item = kvp.GetObject(jenkHash);
				break;
			case DataBagValueType.Struct:
				item = kvp.GetObject(jenkHash);
				break;
			case DataBagValueType.UInt32:
				item = kvp.GetUInt32(jenkHash);
				break;
			case DataBagValueType.Enum32:
				item = kvp.GetUInt32(jenkHash);
				break;
			case DataBagValueType.Flags32:
				item = kvp.GetUInt32(jenkHash);
				break;
			case DataBagValueType.Float:
				item = kvp.GetFloat(jenkHash);
				break;
			case DataBagValueType.Float4:
				item = kvp.GetFloat4(jenkHash);
				break;
			case DataBagValueType.String:
				item = kvp.GetString(jenkHash);
				break;
			case DataBagValueType.Array:
				item = kvp.GetObject(jenkHash);
				break;
			default:
				item = kvp.GetObject(jenkHash);
				break;
			}
		}
		else
		{
			item = null;
		}
	}

	private static void MakeKeyValuePair(string key, object item, DataSchemaField fld, DataSchema schema, out DataBag2 kvp)
	{
		DataSchemaClass dataSchemaClass = new DataSchemaClass();
		DataSchemaField dataSchemaField = new DataSchemaField
		{
			Name = 1620616462u,
			DataType = DataBagValueType.Hash
		};
		DataSchemaField dataSchemaField2 = new DataSchemaField
		{
			Name = 104834034u,
			DataType = DataBagValueType.Object
		};
		switch (fld.ArrayType)
		{
		case DataBagValueType.Hash:
			dataSchemaField.DataType = DataBagValueType.Hash;
			break;
		case DataBagValueType.String:
			dataSchemaField.DataType = DataBagValueType.String;
			break;
		case DataBagValueType.Int16:
			dataSchemaField.DataType = DataBagValueType.Int16;
			break;
		case DataBagValueType.UInt32:
			dataSchemaField.DataType = DataBagValueType.UInt32;
			break;
		case DataBagValueType.Enum32:
			dataSchemaField.DataType = DataBagValueType.Enum32;
			break;
		}
		uint dataSize = 16u;
		if (item is string)
		{
			dataSchemaField2.DataType = DataBagValueType.String;
		}
		else if (item is int)
		{
			dataSchemaField2.DataType = DataBagValueType.Int32;
		}
		else if (item is uint)
		{
			dataSchemaField2.DataType = DataBagValueType.UInt32;
		}
		else if (item is float)
		{
			dataSchemaField2.DataType = DataBagValueType.Float;
		}
		else if (item is Vector4)
		{
			dataSchemaField2.DataType = DataBagValueType.Float4;
			dataSize = 32u;
		}
		else if (item is ulong[])
		{
			dataSchemaField2.DataType = DataBagValueType.Array;
			dataSchemaField2.ArrayType = DataBagValueType.UInt64;
		}
		else if (item is DataBag2[])
		{
			dataSchemaField2.DataType = DataBagValueType.Array;
			dataSchemaField2.ArrayType = DataBagValueType.Struct;
		}
		else if (item is DataBag2 dataBag)
		{
			dataSize = 8 + (dataBag.Class?.DataSize ?? 8);
		}
		dataSchemaClass.Name = 1661349098u;
		dataSchemaClass.DataSize = dataSize;
		dataSchemaClass.Fields = new DataSchemaField[2] { dataSchemaField, dataSchemaField2 };
		dataSchemaClass.BuildFieldsLookup(null);
		dataSchemaField.Offset = 0;
		dataSchemaField2.Offset = 8;
		dataSchemaField2.TypeName = fld.TypeName;
		_ = (uint)fld.TypeName;
		DataBag2 dataBag2 = new DataBag2(dataSchemaClass);
		if (item is int v)
		{
			dataBag2.SetInt32(dataSchemaField2.Name, v);
		}
		else if (item is uint v2)
		{
			dataBag2.SetUInt32(dataSchemaField2.Name, v2);
		}
		else if (item is float v3)
		{
			dataBag2.SetFloat(dataSchemaField2.Name, v3);
		}
		else if (item is Vector4 v4)
		{
			dataBag2.SetFloat4(dataSchemaField2.Name, v4);
		}
		else
		{
			dataBag2.SetObject(dataSchemaField2.Name, item);
		}
		switch (fld.ArrayType)
		{
		case DataBagValueType.Hash:
			dataBag2.SetHash(dataSchemaField.Name, new JenkHash(key));
			break;
		case DataBagValueType.String:
			dataBag2.SetString(dataSchemaField.Name, key);
			break;
		case DataBagValueType.Int16:
		{
			short.TryParse(key, out var result3);
			dataBag2.SetInt16(dataSchemaField.Name, result3);
			break;
		}
		case DataBagValueType.UInt32:
		{
			uint.TryParse(key, out var result2);
			dataBag2.SetUInt32(dataSchemaField.Name, result2);
			break;
		}
		case DataBagValueType.Enum32:
		{
			uint.TryParse(key, out var result);
			dataBag2.SetUInt32(dataSchemaField.Name, result);
			break;
		}
		}
		kvp = dataBag2;
	}

	public static DataBag2 FromXml(string xml, DataSchema schema = null)
	{
		XmlDocument xmlDocument = Xml.TryLoadXmlDocument(xml);
		if (xmlDocument == null)
		{
			return null;
		}
		DataBagValueType fieldType = GetFieldType(xmlDocument.DocumentElement);
		if (fieldType == DataBagValueType.Array)
		{
			string name = xmlDocument.DocumentElement.Name;
			JenkIndex.Ensure(name, "XML");
			DataSchemaClass dataSchemaClass = new DataSchemaClass();
			dataSchemaClass.Name = JenkHash.GenHash(name);
			DataSchemaField dataSchemaField = new DataSchemaField();
			dataSchemaField.Name = dataSchemaClass.Name;
			dataSchemaField.DataType = fieldType;
			dataSchemaField.ArrayType = DataBagValueType.Object;
			dataSchemaClass.Fields = new DataSchemaField[1] { dataSchemaField };
			dataSchemaClass.BuildFieldsLookup(null);
			DataBag2 dataBag = new DataBag2(dataSchemaClass);
			List<DataBag2> list = new List<DataBag2>();
			foreach (object childNode in xmlDocument.DocumentElement.ChildNodes)
			{
				if (childNode is XmlElement node)
				{
					DataBag2 item = FromXml(node, schema);
					list.Add(item);
				}
			}
			dataBag.Set(dataSchemaField.Name, list.ToArray());
			return dataBag;
		}
		return FromXml(xmlDocument.DocumentElement, schema);
	}

	public static DataBag2 FromXml(XmlNode node, DataSchema schema = null, string type = "")
	{
		DataSchemaClass dataSchemaClass = null;
		if (schema != null)
		{
			dataSchemaClass = schema.GetClass(string.IsNullOrEmpty(type) ? node.Name : type);
			if (dataSchemaClass == null)
			{
				_ = node.HasChildNodes;
				return null;
			}
		}
		else
		{
			dataSchemaClass = CreateSchemaClass(node, type);
		}
		if (dataSchemaClass == null)
		{
			return null;
		}
		DataBag2 dataBag = new DataBag2(dataSchemaClass);
		if (dataSchemaClass.FieldsLookup == null)
		{
			return dataBag;
		}
		Dictionary<JenkHash, DataSchemaField> dictionary = new Dictionary<JenkHash, DataSchemaField>();
		foreach (XmlAttribute attribute in node.Attributes)
		{
			DataSchemaField field = dataSchemaClass.GetField(JenkHash.GenHash(attribute.Name));
			if (field != null && field.DataType == DataBagValueType.String)
			{
				dataBag.SetString(field.Name, attribute.Value);
			}
		}
		foreach (XmlNode childNode in node.ChildNodes)
		{
			if (childNode is XmlElement xmlElement)
			{
				uint num = JenkHash.GenHash(xmlElement.Name);
				int num2 = 1;
				string name = xmlElement.Name;
				while (dictionary.ContainsKey(num))
				{
					num = JenkHash.GenHash(name + num2);
					num2++;
				}
				DataSchemaField field2 = dataSchemaClass.GetField(num);
				if (field2 == null)
				{
					continue;
				}
				dictionary[num] = field2;
				switch (field2.DataType)
				{
				case DataBagValueType.Float:
					dataBag.SetFloat(num, Xml.GetFloatAttribute(xmlElement));
					break;
				case DataBagValueType.Float2:
					dataBag.SetFloat2(num, Xml.GetVector2Attributes(xmlElement));
					break;
				case DataBagValueType.Float3:
					dataBag.SetFloat3(num, Xml.GetVector3Attributes(xmlElement));
					break;
				case DataBagValueType.Float4:
					dataBag.SetFloat4(num, Xml.GetVector4Attributes(xmlElement));
					break;
				case DataBagValueType.Float3x4:
					dataBag.SetFloat3x4(num, new Matrix3x4(Xml.GetRawFloatArray(xmlElement)));
					break;
				case DataBagValueType.Float4x4:
					dataBag.SetFloat4x4(num, Matrix4x4Ext.FromArray(Xml.GetRawFloatArray(xmlElement)));
					break;
				case DataBagValueType.Int8:
					dataBag.SetInt8(num, (sbyte)Xml.GetIntAttribute(xmlElement));
					break;
				case DataBagValueType.Int16:
					dataBag.SetInt16(num, (short)Xml.GetIntAttribute(xmlElement));
					break;
				case DataBagValueType.Int32:
					dataBag.SetInt32(num, Xml.GetIntAttribute(xmlElement));
					break;
				case DataBagValueType.Int64:
					dataBag.SetInt64(num, Xml.GetLongAttribute(xmlElement));
					break;
				case DataBagValueType.UInt8:
					dataBag.SetUInt8(num, (byte)Xml.GetUIntAttribute(xmlElement));
					break;
				case DataBagValueType.UInt16:
					dataBag.SetUInt16(num, (ushort)Xml.GetUIntAttribute(xmlElement));
					break;
				case DataBagValueType.UInt32:
					dataBag.SetUInt32(num, Xml.GetUIntAttribute(xmlElement));
					break;
				case DataBagValueType.UInt64:
					dataBag.SetUInt64(num, Xml.GetULongAttribute(xmlElement));
					break;
				case DataBagValueType.Enum8:
					dataBag.SetUInt8(num, (byte)ParseEnumValue(field2, xmlElement.InnerText, schema));
					break;
				case DataBagValueType.Enum16:
					dataBag.SetUInt16(num, (ushort)ParseEnumValue(field2, xmlElement.InnerText, schema));
					break;
				case DataBagValueType.Enum32:
					dataBag.SetUInt32(num, (uint)ParseEnumValue(field2, xmlElement.InnerText, schema));
					break;
				case DataBagValueType.Flags32:
					dataBag.SetUInt32(num, (uint)ParseEnumValue(field2, xmlElement.InnerText, schema));
					break;
				case DataBagValueType.Double:
					dataBag.SetDouble(num, Xml.GetDoubleAttribute(xmlElement));
					break;
				case DataBagValueType.Boolean:
					dataBag.SetBoolean(num, Xml.GetBoolAttribute(xmlElement));
					break;
				case DataBagValueType.Hash:
					dataBag.SetHash(num, JenkHash.GenHash(xmlElement.InnerText));
					JenkIndex.Ensure(xmlElement.InnerText, "XML");
					break;
				case DataBagValueType.FnvHash:
					dataBag.SetFnvHash(num, FnvHash.GenHash(xmlElement.InnerText));
					break;
				case DataBagValueType.Char:
					dataBag.SetChar(num, Xml.GetCharAttribute(xmlElement));
					break;
				case DataBagValueType.String:
					dataBag.SetString(num, xmlElement.InnerText);
					break;
				case DataBagValueType.Array:
					if (field2.ArrayType == DataBagValueType.Object || field2.ArrayType == DataBagValueType.Struct)
					{
						string text4 = Xml.GetStringAttribute(xmlElement, "itemType");
						if (string.IsNullOrEmpty(text4) && (uint)field2.TypeName != 0)
						{
							text4 = field2.TypeName.ToString();
						}
						XmlNodeList xmlNodeList3 = xmlElement.SelectNodes("Item");
						if (xmlNodeList3.Count == 0)
						{
							xmlNodeList3 = xmlElement.SelectNodes("item");
						}
						List<DataBag2> list3 = new List<DataBag2>();
						foreach (XmlNode item2 in xmlNodeList3)
						{
							if (item2 is XmlElement node2)
							{
								string stringAttribute4 = Xml.GetStringAttribute(node2, "type");
								DataBag2 dataBag2 = FromXml(node2, schema, stringAttribute4 ?? text4);
								if (dataBag2 != null)
								{
									list3.Add(dataBag2);
								}
							}
						}
						DataBag2[] v3 = ((list3.Count > 0) ? list3.ToArray() : null);
						dataBag.SetObject(num, v3);
					}
					else if (field2.ArraySize != 0)
					{
						switch (field2.ArrayType)
						{
						case DataBagValueType.Float:
							dataBag.SetEmbeddedArray(num, Xml.GetRawFloatArray(xmlElement));
							break;
						case DataBagValueType.Float2:
							dataBag.SetEmbeddedArray(num, Xml.GetRawVector2Array(xmlElement));
							break;
						case DataBagValueType.Float3:
							dataBag.SetEmbeddedArray(num, Xml.GetRawVector3Array(xmlElement));
							break;
						case DataBagValueType.Float4:
							dataBag.SetEmbeddedArray(num, Xml.GetRawVector4Array(xmlElement));
							break;
						case DataBagValueType.UInt8:
							dataBag.SetEmbeddedArray(num, Xml.GetRawByteArray(xmlElement, 10));
							break;
						case DataBagValueType.UInt16:
							dataBag.SetEmbeddedArray(num, Xml.GetRawUshortArray(xmlElement));
							break;
						case DataBagValueType.UInt32:
							dataBag.SetEmbeddedArray(num, Xml.GetRawUintArray(xmlElement));
							break;
						case DataBagValueType.UInt64:
							dataBag.SetEmbeddedArray(num, Xml.GetRawUlongArray(xmlElement));
							break;
						case DataBagValueType.Int8:
							dataBag.SetEmbeddedArray(num, Xml.GetRawSByteArray(xmlElement));
							break;
						case DataBagValueType.Int16:
							dataBag.SetEmbeddedArray(num, Xml.GetRawShortArray(xmlElement));
							break;
						case DataBagValueType.Int32:
							dataBag.SetEmbeddedArray(num, Xml.GetRawIntArray(xmlElement));
							break;
						case DataBagValueType.Int64:
							dataBag.SetEmbeddedArray(num, Xml.GetRawLongArray(xmlElement));
							break;
						case DataBagValueType.Enum8:
							dataBag.SetEmbeddedArray(num, Xml.GetRawByteArray(xmlElement, 10));
							break;
						case DataBagValueType.Enum16:
							dataBag.SetEmbeddedArray(num, Xml.GetRawUshortArray(xmlElement));
							break;
						case DataBagValueType.Enum32:
							dataBag.SetEmbeddedArray(num, Xml.GetRawUintArray(xmlElement));
							break;
						case DataBagValueType.Flags32:
							dataBag.SetEmbeddedArray(num, Xml.GetRawUintArray(xmlElement));
							break;
						case DataBagValueType.Boolean:
							dataBag.SetEmbeddedArray(num, Xml.GetRawByteArray(xmlElement, 10));
							break;
						case DataBagValueType.Hash:
							dataBag.SetEmbeddedArray(num, Xml.GetHashItemArray(xmlElement));
							break;
						case DataBagValueType.Char:
							dataBag.SetEmbeddedArray(num, Encoding.ASCII.GetBytes(xmlElement.InnerText));
							break;
						case DataBagValueType.Array:
						{
							if ((uint)field2.TypeName == 25)
							{
								XmlNodeList xmlNodeList5 = xmlElement.SelectNodes("Item");
								if (xmlNodeList5.Count == 0)
								{
									xmlNodeList5 = xmlElement.SelectNodes("item");
								}
								List<JenkHash[]> list5 = new List<JenkHash[]>();
								foreach (XmlNode item3 in xmlNodeList5)
								{
									List<JenkHash> list6 = new List<JenkHash>();
									foreach (XmlNode item4 in item3.SelectNodes("Item"))
									{
										if (item4 is XmlElement xmlElement3)
										{
											list6.Add(new JenkHash(xmlElement3.InnerText));
										}
									}
									list5.Add((list6.Count > 0) ? list6.ToArray() : null);
								}
								JenkHash[][] v5 = ((list5.Count > 0) ? list5.ToArray() : null);
								dataBag.SetObject(num, v5);
								break;
							}
							string text5 = Xml.GetStringAttribute(xmlElement, "itemType");
							if (string.IsNullOrEmpty(text5) && (uint)field2.TypeName != 0)
							{
								text5 = field2.TypeName.ToString();
							}
							XmlNodeList xmlNodeList6 = xmlElement.SelectNodes("Item");
							if (xmlNodeList6.Count == 0)
							{
								xmlNodeList6 = xmlElement.SelectNodes("item");
							}
							List<DataBag2[]> list7 = new List<DataBag2[]>();
							foreach (XmlNode item5 in xmlNodeList6)
							{
								List<DataBag2> list8 = new List<DataBag2>();
								foreach (XmlNode item6 in item5.SelectNodes("Item"))
								{
									if (item6 is XmlElement node3)
									{
										string stringAttribute5 = Xml.GetStringAttribute(node3, "type");
										DataBag2 dataBag3 = FromXml(node3, schema, stringAttribute5 ?? text5);
										if (dataBag3 != null)
										{
											list8.Add(dataBag3);
										}
									}
								}
								list7.Add((list8.Count > 0) ? list8.ToArray() : null);
							}
							DataBag2[][] v6 = ((list7.Count > 0) ? list7.ToArray() : null);
							dataBag.SetObject(num, v6);
							break;
						}
						case DataBagValueType.String:
						{
							XmlNodeList xmlNodeList4 = xmlElement.SelectNodes("Item");
							if (xmlNodeList4.Count == 0)
							{
								xmlNodeList4 = xmlElement.SelectNodes("item");
							}
							List<string> list4 = new List<string>();
							foreach (XmlNode item7 in xmlNodeList4)
							{
								list4.Add(item7.InnerText);
							}
							string[] v4 = ((list4.Count > 0) ? list4.ToArray() : null);
							dataBag.SetObject(num, v4);
							break;
						}
						}
					}
					else
					{
						switch (field2.ArrayType)
						{
						case DataBagValueType.Hash:
							dataBag.SetObject(num, Xml.GetHashItemArray(xmlElement));
							break;
						case DataBagValueType.String:
							dataBag.SetObject(num, Xml.GetStringItemArray(xmlElement));
							break;
						case DataBagValueType.UInt8:
							dataBag.SetObject(num, Xml.GetRawByteArray(xmlElement, 10));
							break;
						case DataBagValueType.UInt16:
							dataBag.SetObject(num, Xml.GetRawUshortArray(xmlElement));
							break;
						case DataBagValueType.UInt32:
							dataBag.SetObject(num, Xml.GetRawUintArray(xmlElement));
							break;
						case DataBagValueType.UInt64:
							dataBag.SetObject(num, Xml.GetRawUlongArray(xmlElement));
							break;
						case DataBagValueType.Int8:
							dataBag.SetObject(num, Xml.GetRawSByteArray(xmlElement, 10));
							break;
						case DataBagValueType.Int16:
							dataBag.SetObject(num, Xml.GetRawShortArray(xmlElement));
							break;
						case DataBagValueType.Int32:
							dataBag.SetObject(num, Xml.GetRawIntArray(xmlElement));
							break;
						case DataBagValueType.Int64:
							dataBag.SetObject(num, Xml.GetRawLongArray(xmlElement));
							break;
						case DataBagValueType.Float:
							dataBag.SetObject(num, Xml.GetRawFloatArray(xmlElement));
							break;
						case DataBagValueType.Float2:
							dataBag.SetObject(num, Xml.GetRawVector2Array(xmlElement));
							break;
						case DataBagValueType.Float3:
							dataBag.SetObject(num, Xml.GetRawVector4Array(xmlElement));
							break;
						case DataBagValueType.Float4:
							dataBag.SetObject(num, Xml.GetRawVector4Array(xmlElement));
							break;
						case DataBagValueType.Boolean:
							dataBag.SetObject(num, Xml.GetRawBoolArray(xmlElement));
							break;
						case DataBagValueType.Enum32:
							dataBag.SetObject(num, Xml.GetRawUintArray(xmlElement));
							break;
						}
					}
					break;
				case DataBagValueType.Lookup:
				{
					string text3 = Xml.GetStringAttribute(xmlElement, "itemType");
					if (string.IsNullOrEmpty(text3) && (uint)field2.TypeName != 0)
					{
						text3 = field2.TypeName.ToString();
					}
					XmlNodeList xmlNodeList = xmlElement.SelectNodes("Item");
					if (xmlNodeList.Count == 0)
					{
						xmlNodeList = xmlElement.SelectNodes("item");
					}
					List<DataBag2> list = new List<DataBag2>();
					foreach (XmlNode item8 in xmlNodeList)
					{
						if (!(item8 is XmlElement xmlElement2))
						{
							continue;
						}
						string stringAttribute = Xml.GetStringAttribute(xmlElement2, "key");
						string stringAttribute2 = Xml.GetStringAttribute(xmlElement2, "type");
						object obj = null;
						switch (stringAttribute2)
						{
						case "String":
							obj = xmlElement2.InnerText;
							break;
						case "Int":
						{
							int.TryParse(xmlElement2.InnerText, out var result);
							obj = result;
							break;
						}
						case "Uint":
						{
							uint.TryParse(xmlElement2.InnerText, out var result2);
							obj = result2;
							break;
						}
						case "Float":
						{
							FloatUtil.TryParse(xmlElement2.InnerText, out var f);
							obj = f;
							break;
						}
						case "Float4":
							obj = Xml.GetVector4Attributes(xmlElement2);
							break;
						case "ULongs":
							obj = Xml.GetRawUlongArray(xmlElement2);
							break;
						case "Array":
						{
							string stringAttribute3 = Xml.GetStringAttribute(xmlElement2, "itemType");
							XmlNodeList? xmlNodeList2 = xmlElement2.SelectNodes("Item");
							List<DataBag2> list2 = new List<DataBag2>();
							foreach (XmlNode item9 in xmlNodeList2)
							{
								DataBag2 item = FromXml(item9, schema, stringAttribute3);
								list2.Add(item);
							}
							obj = list2.ToArray();
							break;
						}
						default:
							obj = FromXml(xmlElement2, schema, stringAttribute2 ?? text3);
							break;
						}
						MakeKeyValuePair(stringAttribute, obj, field2, schema, out var kvp);
						list.Add(kvp);
					}
					dataBag.SetObject(num, (list.Count > 0) ? list.ToArray() : null);
					break;
				}
				case DataBagValueType.Object:
				{
					string text2 = Xml.GetStringAttribute(xmlElement, "type");
					if (string.IsNullOrEmpty(text2) && (uint)field2.TypeName != 0)
					{
						text2 = field2.TypeName.ToString();
					}
					if (field2.TypeName.Hash == 2)
					{
						byte[] rawByteArray = Xml.GetRawByteArray(xmlElement);
						dataBag.SetObject(num, rawByteArray);
					}
					else
					{
						DataBag2 v2 = FromXml(xmlElement, schema, text2);
						dataBag.SetObject(num, v2);
					}
					break;
				}
				case DataBagValueType.Struct:
				{
					string text = Xml.GetStringAttribute(xmlElement, "type");
					if (string.IsNullOrEmpty(text) && (uint)field2.TypeName != 0)
					{
						text = field2.TypeName.ToString();
					}
					DataBag2 v = FromXml(xmlElement, schema, text);
					dataBag.SetObject(num, v);
					break;
				}
				}
			}
			else if (childNode is XmlText xmlText)
			{
				dataBag.SetString(0u, xmlText.Value);
			}
			else
			{
				_ = childNode is XmlComment;
			}
		}
		return dataBag;
	}

	private static DataSchemaClass CreateSchemaClass(XmlNode node, string name = "")
	{
		if (string.IsNullOrEmpty(name))
		{
			name = node.Name;
		}
		JenkIndex.Ensure(name, "XML");
		DataSchemaClass dataSchemaClass = new DataSchemaClass();
		dataSchemaClass.Name = JenkHash.GenHash(name);
		List<DataSchemaField> list = new List<DataSchemaField>();
		Dictionary<JenkHash, DataSchemaField> dictionary = new Dictionary<JenkHash, DataSchemaField>();
		uint num = 0u;
		foreach (XmlAttribute attribute in node.Attributes)
		{
			JenkIndex.Ensure(attribute.Name, "XML");
			DataSchemaField dataSchemaField = new DataSchemaField();
			dataSchemaField.Name = JenkHash.GenHash(attribute.Name);
			dataSchemaField.DataType = DataBagValueType.String;
			dataSchemaField.IsAttribute = true;
			list.Add(dataSchemaField);
		}
		foreach (XmlNode childNode in node.ChildNodes)
		{
			if (childNode is XmlElement xmlElement)
			{
				DataBagValueType fieldType = GetFieldType(xmlElement);
				uint length = DataBagValueTypes.GetLength(fieldType);
				JenkIndex.Ensure(xmlElement.Name, "XML");
				DataSchemaField dataSchemaField2 = new DataSchemaField();
				dataSchemaField2.Name = JenkHash.GenHash(xmlElement.Name);
				dataSchemaField2.DataType = fieldType;
				dataSchemaField2.IsAttribute = false;
				dataSchemaField2.Offset = ((length == 0 && fieldType != DataBagValueType.Struct) ? (-1) : ((int)num));
				list.Add(dataSchemaField2);
				num += length;
				int num2 = 1;
				string name2 = xmlElement.Name;
				string text = name2;
				while (dictionary.ContainsKey(dataSchemaField2.Name))
				{
					text = name2 + num2;
					JenkIndex.Ensure(text, "XML");
					dataSchemaField2.Name = JenkHash.GenHash(text);
					num2++;
				}
				dictionary[dataSchemaField2.Name] = dataSchemaField2;
				switch (fieldType)
				{
				case DataBagValueType.Array:
				{
					dataSchemaField2.ArrayType = DataBagValueType.Object;
					XmlNode xmlNode2 = childNode.SelectSingleNode("Item") ?? childNode.SelectSingleNode("item");
					if (xmlNode2 != null)
					{
						if (xmlNode2.Attributes.Count == 0 && xmlNode2.ChildNodes.Count != 0 && xmlNode2.ChildNodes.Count == 1 && xmlNode2.ChildNodes[0] is XmlText)
						{
							dataSchemaField2.ArrayType = DataBagValueType.String;
						}
						break;
					}
					string stringAttribute = Xml.GetStringAttribute(xmlElement, "content");
					if (!(stringAttribute == "int_array"))
					{
						if (stringAttribute == null)
						{
						}
					}
					else
					{
						dataSchemaField2.ArrayType = DataBagValueType.UInt32;
					}
					break;
				}
				case DataBagValueType.Lookup:
					dataSchemaField2.ArrayType = DataBagValueType.String;
					break;
				}
			}
			else if (childNode is XmlText)
			{
				DataSchemaField dataSchemaField3 = new DataSchemaField();
				dataSchemaField3.Name = 0u;
				dataSchemaField3.DataType = DataBagValueType.String;
				list.Add(dataSchemaField3);
			}
			else
			{
				_ = childNode is XmlComment;
			}
		}
		dataSchemaClass.DataSize = num;
		dataSchemaClass.Fields = list.ToArray();
		dataSchemaClass.BuildFieldsLookup(null);
		return dataSchemaClass;
	}

	private static DataBagValueType GetFieldType(XmlElement elem)
	{
		if (elem.ChildNodes.Count == 0)
		{
			if (elem.Attributes.Count == 0)
			{
				return DataBagValueType.String;
			}
			if (elem.Attributes.Count == 1)
			{
				string text = elem.Attributes[0].Name.ToLowerInvariant();
				if (text == "value")
				{
					string value = elem.Attributes[0].Value;
					if (value.StartsWith("0x"))
					{
						if (value.Length == 18)
						{
							return DataBagValueType.UInt64;
						}
						return DataBagValueType.UInt32;
					}
					if (int.TryParse(value, out var _))
					{
						return DataBagValueType.Int32;
					}
					if (FloatUtil.TryParse(value, out var _))
					{
						return DataBagValueType.Float;
					}
					if (bool.TryParse(value, out var _))
					{
						return DataBagValueType.Boolean;
					}
					if (value.EndsWith("f"))
					{
						string text2 = value.Substring(0, value.Length - 1);
						if (FloatUtil.TryParse(text2, out var _))
						{
							elem.Attributes[0].Value = text2;
							return DataBagValueType.Float;
						}
					}
					return DataBagValueType.String;
				}
				_ = text == "type";
				return DataBagValueType.Object;
			}
			if (elem.Attributes.Count == 2)
			{
				if (elem.Attributes[0].Name.ToLowerInvariant() == "x" && elem.Attributes[1].Name.ToLowerInvariant() == "y")
				{
					return DataBagValueType.Float2;
				}
			}
			else if (elem.Attributes.Count == 3)
			{
				if (elem.Attributes[0].Name.ToLowerInvariant() == "x" && elem.Attributes[1].Name.ToLowerInvariant() == "y" && elem.Attributes[2].Name.ToLowerInvariant() == "z")
				{
					return DataBagValueType.Float3;
				}
			}
			else if (elem.Attributes.Count == 4 && elem.Attributes[0].Name.ToLowerInvariant() == "x" && elem.Attributes[1].Name.ToLowerInvariant() == "y" && elem.Attributes[2].Name.ToLowerInvariant() == "z" && elem.Attributes[3].Name.ToLowerInvariant() == "w")
			{
				return DataBagValueType.Float4;
			}
			return DataBagValueType.Object;
		}
		if (elem.ChildNodes.Count == 1 && elem.ChildNodes[0] is XmlText)
		{
			string stringAttribute = Xml.GetStringAttribute(elem, "content");
			if (!(stringAttribute == "int_array"))
			{
				if ((stringAttribute != null && stringAttribute.Length == 0) || stringAttribute != null)
				{
				}
				return DataBagValueType.String;
			}
			return DataBagValueType.Array;
		}
		bool flag = true;
		bool flag2 = false;
		foreach (XmlNode childNode in elem.ChildNodes)
		{
			if (childNode is XmlElement xmlElement)
			{
				if (xmlElement.Name != "Item" && xmlElement.Name != "item")
				{
					flag = false;
					break;
				}
				if (xmlElement.Attributes.Count >= 1 && xmlElement.Attributes[0].Name.ToLowerInvariant() == "key")
				{
					flag2 = true;
				}
				continue;
			}
			if (childNode is XmlText)
			{
				flag = false;
				break;
			}
			if (!(childNode is XmlComment))
			{
				flag = false;
				break;
			}
		}
		if (flag)
		{
			if (flag2)
			{
				return DataBagValueType.Lookup;
			}
			return DataBagValueType.Array;
		}
		return DataBagValueType.Object;
	}

	public AttributeCollection GetAttributes()
	{
		return TypeDescriptor.GetAttributes(this, noCustomTypeDesc: true);
	}

	public string GetClassName()
	{
		return TypeDescriptor.GetClassName(this, noCustomTypeDesc: true);
	}

	public string GetComponentName()
	{
		return TypeDescriptor.GetComponentName(this, noCustomTypeDesc: true);
	}

	public TypeConverter GetConverter()
	{
		return TypeDescriptor.GetConverter(this, noCustomTypeDesc: true);
	}

	public EventDescriptor GetDefaultEvent()
	{
		return TypeDescriptor.GetDefaultEvent(this, noCustomTypeDesc: true);
	}

	public PropertyDescriptor GetDefaultProperty()
	{
		return TypeDescriptor.GetDefaultProperty(this, noCustomTypeDesc: true);
	}

	public object GetEditor(Type editorBaseType)
	{
		return TypeDescriptor.GetEditor(this, editorBaseType, noCustomTypeDesc: true);
	}

	public EventDescriptorCollection GetEvents()
	{
		return TypeDescriptor.GetEvents(this, noCustomTypeDesc: true);
	}

	public EventDescriptorCollection GetEvents(Attribute[] attributes)
	{
		return TypeDescriptor.GetEvents(this, attributes, noCustomTypeDesc: true);
	}

	public PropertyDescriptorCollection GetProperties()
	{
		PropertyDescriptorCollection propertyDescriptorCollection = new PropertyDescriptorCollection(null);
		if (Class?.Fields != null)
		{
			DataSchemaField[] fields = Class.Fields;
			foreach (DataSchemaField dataSchemaField in fields)
			{
				propertyDescriptorCollection.Add(new DataBag2ValuePropertyDescriptor(this, dataSchemaField.Name));
			}
		}
		return propertyDescriptorCollection;
	}

	public PropertyDescriptorCollection GetProperties(Attribute[] attributes)
	{
		return GetProperties();
	}

	public object GetPropertyOwner(PropertyDescriptor pd)
	{
		return this;
	}

	public override string ToString()
	{
		return Class?.Name.ToString() ?? base.ToString();
	}
}
