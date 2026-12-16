using System.Numerics;
using System.Runtime.InteropServices;

namespace Vanta.Core.Engine;

[StructLayout(LayoutKind.Explicit)]
public struct NodeAppValue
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
	public int Int;

	[FieldOffset(4)]
	public bool Bool;

	[FieldOffset(4)]
	public float X;

	[FieldOffset(8)]
	public float Y;

	[FieldOffset(12)]
	public float Z;

	[FieldOffset(16)]
	public float W;

	public NodeAppValue()
	{
		Type = BaseFieldType.None;
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Vec4 = default;
		Int = 0;
		Bool = false;
		X = 0f;
		Y = 0f;
		Z = 0f;
		W = 0f;
	}

	public NodeAppValue(in BaseValue v)
	{
		Float = 0f;
		Vec2 = default;
		Vec3 = default;
		Int = 0;
		Bool = false;
		X = 0f;
		Y = 0f;
		Z = 0f;
		W = 0f;
		Type = v.Type;
		Vec4 = v.Vec4;
	}

	public BaseValue ToBaseValue()
	{
		BaseValue result = new BaseValue();
		result.Type = Type;
		result.Vec4 = Vec4;
		return result;
	}
}
