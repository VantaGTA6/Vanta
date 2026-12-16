using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Shaders;

public class ShaderVar
{
	public ShaderVarBuffer Owner;

	public ShaderVarType Type;

	public string Name;

	public int Count;

	public int Offset;

	public int Length;

	public ShaderVar(ShaderVarType type, string name, int count = 1)
	{
		Type = type;
		Name = name;
		Count = count;
		Length = ShaderVarTypes.GetSizeInBytes(type) * count;
	}

	public ShaderVar(ShaderVarType type, string name, int count, int offset)
	{
		Type = type;
		Name = name;
		Count = count;
		Offset = offset;
		Length = ShaderVarTypes.GetSizeInBytes(type) * count;
	}

	public ShaderVar(Type structType, string name, int count = 1)
	{
		Type = ShaderVarType.Struct;
		Name = name;
		Count = count;
		Length = Marshal.SizeOf(structType) * count;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(int i)
	{
		BufferUtil.WriteInt(Owner.Data, Offset, i);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(uint u)
	{
		BufferUtil.WriteUint(Owner.Data, Offset, u);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(float f)
	{
		BufferUtil.WriteSingle(Owner.Data, Offset, f);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref Vector2 f)
	{
		BufferUtil.WriteVector2(Owner.Data, Offset, ref f);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref Vector3 f)
	{
		BufferUtil.WriteVector3(Owner.Data, Offset, ref f);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref Vector4 f)
	{
		BufferUtil.WriteVector4(Owner.Data, Offset, ref f);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref ColourF c)
	{
		BufferUtil.WriteColourF(Owner.Data, Offset, ref c);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref Matrix3x4 m)
	{
		BufferUtil.WriteMatrix3x4(Owner.Data, Offset, ref m);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref Matrix4x4 m)
	{
		BufferUtil.WriteMatrix4x4(Owner.Data, Offset, ref m);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void Set(ref Quaternion q)
	{
		BufferUtil.WriteQuaternion(Owner.Data, Offset, ref q);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetStruct<T>(ref T s) where T : unmanaged
	{
		BufferUtil.WriteStruct(Owner.Data, Offset, ref s);
		Owner.IsDirty = true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void SetArray<T>(T[] a) where T : unmanaged
	{
		BufferUtil.WriteArray(Owner.Data, Offset, a);
		Owner.IsDirty = true;
	}
}
