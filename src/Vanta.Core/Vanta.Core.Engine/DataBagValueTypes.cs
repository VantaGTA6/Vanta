namespace Vanta.Core.Engine;

public class DataBagValueTypes
{
	public static uint GetLength(DataBagValueType t)
	{
		switch (t)
		{
		case DataBagValueType.None:
		case DataBagValueType.String:
		case DataBagValueType.Array:
		case DataBagValueType.Object:
		case DataBagValueType.Lookup:
			return 0u;
		case DataBagValueType.Float:
			return 4u;
		case DataBagValueType.Float2:
			return 8u;
		case DataBagValueType.Float3:
			return 12u;
		case DataBagValueType.Float4:
			return 16u;
		case DataBagValueType.Float3x4:
			return 48u;
		case DataBagValueType.Float4x4:
			return 64u;
		case DataBagValueType.UInt8:
			return 1u;
		case DataBagValueType.UInt16:
			return 2u;
		case DataBagValueType.UInt32:
			return 4u;
		case DataBagValueType.UInt64:
			return 8u;
		case DataBagValueType.Int8:
			return 1u;
		case DataBagValueType.Int16:
			return 2u;
		case DataBagValueType.Int32:
			return 4u;
		case DataBagValueType.Int64:
			return 8u;
		case DataBagValueType.Double:
			return 8u;
		case DataBagValueType.Enum8:
			return 1u;
		case DataBagValueType.Enum16:
			return 2u;
		case DataBagValueType.Enum32:
			return 4u;
		case DataBagValueType.Flags32:
			return 4u;
		case DataBagValueType.Boolean:
			return 1u;
		case DataBagValueType.Hash:
			return 4u;
		case DataBagValueType.FnvHash:
			return 8u;
		case DataBagValueType.Char:
			return 1u;
		case DataBagValueType.Struct:
			return 0u;
		default:
			return 0u;
		}
	}

	public static string GetCSharpType(DataBagValueType t, DataBagValueType dataType = DataBagValueType.None)
	{
		return t switch
		{
			DataBagValueType.String => "string", 
			DataBagValueType.Array => GetCSharpType(dataType) + "[]", 
			DataBagValueType.Lookup => "DataBag2[]", 
			DataBagValueType.Object => "DataBag2", 
			DataBagValueType.Float => "float", 
			DataBagValueType.Float2 => "Vector2", 
			DataBagValueType.Float3 => "Vector3", 
			DataBagValueType.Float4 => "Vector4", 
			DataBagValueType.Float3x4 => "Matrix3x4", 
			DataBagValueType.Float4x4 => "Matrix", 
			DataBagValueType.UInt8 => "byte", 
			DataBagValueType.UInt16 => "ushort", 
			DataBagValueType.UInt32 => "uint", 
			DataBagValueType.UInt64 => "ulong", 
			DataBagValueType.Int8 => "sbyte", 
			DataBagValueType.Int16 => "short", 
			DataBagValueType.Int32 => "int", 
			DataBagValueType.Int64 => "long", 
			DataBagValueType.Double => "double", 
			DataBagValueType.Enum8 => "byte", 
			DataBagValueType.Enum16 => "ushort", 
			DataBagValueType.Enum32 => "uint", 
			DataBagValueType.Flags32 => "uint", 
			DataBagValueType.Boolean => "bool", 
			DataBagValueType.Hash => "JenkHash", 
			DataBagValueType.FnvHash => "FnvHash", 
			DataBagValueType.Char => "byte", 
			DataBagValueType.Struct => "DataBag2", 
			_ => "NOTYPE", 
		};
	}

	public static BaseFieldType GetBaseFieldType(DataBagValueType dataType)
	{
		return dataType switch
		{
			DataBagValueType.Float => BaseFieldType.Float, 
			DataBagValueType.Float2 => BaseFieldType.Vector2, 
			DataBagValueType.Float3 => BaseFieldType.Vector3, 
			DataBagValueType.Float4 => BaseFieldType.Vector4, 
			DataBagValueType.Float3x4 => BaseFieldType.None, 
			DataBagValueType.Float4x4 => BaseFieldType.None, 
			DataBagValueType.UInt8 => BaseFieldType.Integer, 
			DataBagValueType.UInt16 => BaseFieldType.Integer, 
			DataBagValueType.UInt32 => BaseFieldType.Integer, 
			DataBagValueType.UInt64 => BaseFieldType.None, 
			DataBagValueType.Int8 => BaseFieldType.Integer, 
			DataBagValueType.Int16 => BaseFieldType.Integer, 
			DataBagValueType.Int32 => BaseFieldType.Integer, 
			DataBagValueType.Int64 => BaseFieldType.Integer, 
			DataBagValueType.Double => BaseFieldType.None, 
			DataBagValueType.String => BaseFieldType.String, 
			DataBagValueType.Boolean => BaseFieldType.Boolean, 
			DataBagValueType.Hash => BaseFieldType.String, 
			DataBagValueType.Char => BaseFieldType.String, 
			DataBagValueType.FnvHash => BaseFieldType.String, 
			DataBagValueType.Enum8 => BaseFieldType.String, 
			DataBagValueType.Enum16 => BaseFieldType.String, 
			DataBagValueType.Enum32 => BaseFieldType.String, 
			DataBagValueType.Flags32 => BaseFieldType.String, 
			DataBagValueType.Array => BaseFieldType.None, 
			DataBagValueType.Object => BaseFieldType.None, 
			DataBagValueType.Struct => BaseFieldType.None, 
			DataBagValueType.Lookup => BaseFieldType.None, 
			_ => BaseFieldType.None, 
		};
	}

	public static int GetBaseFieldDecimalPlaces(DataBagValueType dataType)
	{
		return dataType switch
		{
			DataBagValueType.Float => 5, 
			DataBagValueType.Float2 => 5, 
			DataBagValueType.Float3 => 5, 
			DataBagValueType.Float4 => 5, 
			DataBagValueType.Double => 10, 
			_ => 0, 
		};
	}

	public static void GetBaseFieldMinMax(DataBagValueType dataType, out decimal min, out decimal max)
	{
		min = 0m;
		max = 0m;
		switch (dataType)
		{
		case DataBagValueType.UInt8:
			max = 255m;
			break;
		case DataBagValueType.UInt16:
			max = 65535m;
			break;
		case DataBagValueType.UInt32:
			max = 4294967295m;
			break;
		case DataBagValueType.Int8:
			min = -128m;
			max = 127m;
			break;
		case DataBagValueType.Int16:
			min = -32768m;
			max = 32767m;
			break;
		case DataBagValueType.Int32:
			min = -2147483648m;
			max = 2147483647m;
			break;
		case DataBagValueType.Int64:
			min = -9223372036854775808m;
			max = 9223372036854775807m;
			break;
		case DataBagValueType.Float:
		case DataBagValueType.Float2:
		case DataBagValueType.Float3:
		case DataBagValueType.Float4:
		case DataBagValueType.Float3x4:
		case DataBagValueType.Float4x4:
		case DataBagValueType.UInt64:
		case DataBagValueType.Double:
			break;
		}
	}
}
