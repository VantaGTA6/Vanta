using Vanta.Core.Engine;

namespace Vanta.Core.Shaders;

public static class ShaderVarTypes
{
	public static int GetSizeInBytes(ShaderVarType t)
	{
		return t switch
		{
			ShaderVarType.None => 0, 
			ShaderVarType.Float => 4, 
			ShaderVarType.Float2 => 8, 
			ShaderVarType.Float3 => 12, 
			ShaderVarType.Float4 => 16, 
			ShaderVarType.Float3x4 => 48, 
			ShaderVarType.Float4x4 => 64, 
			ShaderVarType.UInt => 4, 
			ShaderVarType.UInt2 => 8, 
			ShaderVarType.UInt3 => 12, 
			ShaderVarType.UInt4 => 16, 
			ShaderVarType.Int => 4, 
			ShaderVarType.Int2 => 8, 
			ShaderVarType.Int3 => 12, 
			ShaderVarType.Int4 => 16, 
			_ => 0, 
		};
	}

	public static DataBagValueType GetDataBagType(ShaderVarType t)
	{
		return t switch
		{
			ShaderVarType.Float => DataBagValueType.Float, 
			ShaderVarType.Float2 => DataBagValueType.Float2, 
			ShaderVarType.Float3 => DataBagValueType.Float3, 
			ShaderVarType.Float4 => DataBagValueType.Float4, 
			ShaderVarType.Float3x4 => DataBagValueType.Float3x4, 
			ShaderVarType.Float4x4 => DataBagValueType.Float4x4, 
			ShaderVarType.UInt => DataBagValueType.UInt32, 
			ShaderVarType.UInt2 => DataBagValueType.Array, 
			ShaderVarType.UInt3 => DataBagValueType.Array, 
			ShaderVarType.UInt4 => DataBagValueType.Array, 
			ShaderVarType.Int => DataBagValueType.Int32, 
			ShaderVarType.Int2 => DataBagValueType.Array, 
			ShaderVarType.Int3 => DataBagValueType.Array, 
			ShaderVarType.Int4 => DataBagValueType.Array, 
			_ => DataBagValueType.None, 
		};
	}

	public static DataBagValueType GetDataBagArrayType(ShaderVarType t)
	{
		switch (t)
		{
		default:
			return DataBagValueType.None;
		case ShaderVarType.UInt2:
		case ShaderVarType.UInt3:
		case ShaderVarType.UInt4:
			return DataBagValueType.UInt32;
		case ShaderVarType.Int2:
		case ShaderVarType.Int3:
		case ShaderVarType.Int4:
			return DataBagValueType.Int32;
		}
	}

	public static uint GetDataBagArraySize(ShaderVarType t, uint count)
	{
		return t switch
		{
			ShaderVarType.UInt2 => 2 * count, 
			ShaderVarType.UInt3 => 3 * count, 
			ShaderVarType.UInt4 => 4 * count, 
			ShaderVarType.Int2 => 2 * count, 
			ShaderVarType.Int3 => 3 * count, 
			ShaderVarType.Int4 => 4 * count, 
			_ => 0u, 
		};
	}
}
