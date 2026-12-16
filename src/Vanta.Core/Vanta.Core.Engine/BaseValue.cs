using System.Numerics;
using System.Runtime.InteropServices;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

[StructLayout(LayoutKind.Explicit)]
public struct BaseValue : MetaNode
{
	[FieldOffset(0)]
	public BaseFieldType Type;

	[FieldOffset(4)]
	public float Float;

	[FieldOffset(4)]
	public Vector2 Vec2;

	[FieldOffset(4)]
	public Vector3 Vec3;

	[FieldOffset(4)]
	public Vector4 Vec4;

	[FieldOffset(4)]
	public ColourF Colour;

	[FieldOffset(4)]
	public Quaternion Quat;

	[FieldOffset(4)]
	public bool Bool;

	[FieldOffset(4)]
	public long Long;

	[FieldOffset(4)]
	public byte Byte;

	[FieldOffset(4)]
	public uint UInt;

	[FieldOffset(4)]
	public ulong ULong;

	[FieldOffset(4)]
	public ushort UShort;

	[FieldOffset(4)]
	public double Double;

	[FieldOffset(20)]
	public uint Flags;

	[FieldOffset(24)]
	public object Object;

	public int Int
	{
		get
		{
			return (int)Long;
		}
		set
		{
			Long = value;
		}
	}

	public sbyte SByte
	{
		get
		{
			return (sbyte)Long;
		}
		set
		{
			Long = value;
		}
	}

	public short Short
	{
		get
		{
			return (short)Long;
		}
		set
		{
			Long = value;
		}
	}

	public string String
	{
		get
		{
			return Object as string;
		}
		set
		{
			Object = value;
		}
	}

	public BaseObject BaseObject
	{
		get
		{
			return Object as BaseObject;
		}
		set
		{
			Object = value;
		}
	}

	public BaseObject[] BaseObjectArray
	{
		get
		{
			return Object as BaseObject[];
		}
		set
		{
			Object = value;
		}
	}

	public BaseValue()
	{
		Type = BaseFieldType.None;
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
	}

	public BaseValue(float val)
	{
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Float;
		Float = val;
	}

	public BaseValue(in Vector2 val)
	{
		Float = 0f;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Vector2;
		Vec2 = val;
	}

	public BaseValue(in Vector3 val)
	{
		Float = 0f;
		Vec2 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Vector3;
		Vec3 = val;
	}

	public BaseValue(in Vector4 val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Vector4;
		Vec4 = val;
	}

	public BaseValue(in ColourF val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Vector4;
		Colour = val;
	}

	public BaseValue(in Quaternion val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Vector4;
		Quat = val;
	}

	public BaseValue(int val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		Int = val;
	}

	public BaseValue(bool val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Boolean;
		Bool = val;
	}

	public BaseValue(long val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		Long = val;
	}

	public BaseValue(byte val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		Byte = val;
	}

	public BaseValue(uint val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		UInt = val;
	}

	public BaseValue(ulong val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		ULong = val;
	}

	public BaseValue(sbyte val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		SByte = val;
	}

	public BaseValue(short val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		Short = val;
	}

	public BaseValue(ushort val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		Double = 0.0;
		Flags = 0u;
		Object = null;
		Type = BaseFieldType.Integer;
		UShort = val;
	}

	public BaseValue(string val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Type = BaseFieldType.String;
		Object = val;
	}

	public BaseValue(BaseObject val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Type = BaseFieldType.Object;
		Object = val;
	}

	public BaseValue(BaseObject[] val)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Colour = default;
		Quat = default;
		Bool = false;
		Long = 0L;
		Byte = 0;
		UInt = 0u;
		ULong = 0uL;
		UShort = 0;
		Double = 0.0;
		Flags = 0u;
		Type = BaseFieldType.ObjectArray;
		Object = val;
	}

	public void Read(MetaNodeReader reader)
	{
		Type = reader.ReadEnum("@Type", BaseFieldType.None);
		switch (Type)
		{
		case BaseFieldType.Float:
			Float = reader.ReadSingle("@Value");
			break;
		case BaseFieldType.Vector2:
			Vec2 = FloatUtil.ParseVector2String(reader.ReadString("@Value"));
			break;
		case BaseFieldType.Vector3:
			Vec3 = FloatUtil.ParseVector3String(reader.ReadString("@Value"));
			break;
		case BaseFieldType.Vector4:
			Vec4 = FloatUtil.ParseVector4String(reader.ReadString("@Value"));
			break;
		case BaseFieldType.Integer:
			Long = reader.ReadInt64("@Value", 0L);
			break;
		case BaseFieldType.Boolean:
			Bool = reader.ReadBool("@Value");
			break;
		case BaseFieldType.String:
			String = reader.ReadString("@Value");
			break;
		case BaseFieldType.None:
		case BaseFieldType.Object:
		case BaseFieldType.ObjectArray:
			break;
		}
	}

	public void Write(MetaNodeWriter writer)
	{
		Write(writer, writeType: true);
	}

	public void Write(MetaNodeWriter writer, bool writeType)
	{
		if (writeType)
		{
			writer.WriteEnum("@Type", in Type);
		}
		switch (Type)
		{
		case BaseFieldType.Float:
			writer.WriteSingle("@Value", Float);
			break;
		case BaseFieldType.Vector2:
			writer.WriteString("@Value", FloatUtil.GetVector2String(Vec2));
			break;
		case BaseFieldType.Vector3:
			writer.WriteString("@Value", FloatUtil.GetVector3String(Vec3));
			break;
		case BaseFieldType.Vector4:
			writer.WriteString("@Value", FloatUtil.GetVector4String(Vec4));
			break;
		case BaseFieldType.Integer:
			writer.WriteInt64("@Value", Long);
			break;
		case BaseFieldType.Boolean:
			writer.WriteBool("@Value", Bool);
			break;
		case BaseFieldType.String:
			writer.WriteString("@Value", String);
			break;
		case BaseFieldType.None:
		case BaseFieldType.Object:
		case BaseFieldType.ObjectArray:
			break;
		}
	}

	public override string ToString()
	{
		string value = "";
		switch (Type)
		{
		case BaseFieldType.Float:
			value = FloatUtil.ToString(Float);
			break;
		case BaseFieldType.Vector2:
			value = FloatUtil.GetVector2String(Vec2);
			break;
		case BaseFieldType.Vector3:
			value = FloatUtil.GetVector3String(Vec3);
			break;
		case BaseFieldType.Vector4:
			value = FloatUtil.GetVector4String(Vec4);
			break;
		case BaseFieldType.Integer:
			value = Long.ToString();
			break;
		case BaseFieldType.Boolean:
			value = Bool.ToString();
			break;
		case BaseFieldType.String:
			value = String;
			break;
		}
		return $"{Type} : {value}";
	}
}
