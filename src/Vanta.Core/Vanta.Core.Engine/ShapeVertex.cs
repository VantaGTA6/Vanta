using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct ShapeVertex : IEquatable<ShapeVertex>
{
	public Vector4 Position;

	public Vector3 Normal;

	public Colour Colour;

	public Vector2 Texcoord;

	public Vector4 Tangent;

	public ShapeVertex(in Vector4 position, in Vector3 normal)
	{
		Position = position;
		Normal = normal;
		Colour = Colour.White;
		Texcoord = Vector2.Zero;
		Tangent = new Vector4(normal, 0f);
	}

	public ShapeVertex(in Vector4 position, in Vector3 normal, in Vector2 texcoord, in Vector4 tangent)
	{
		Position = position;
		Normal = normal;
		Colour = Colour.White;
		Texcoord = texcoord;
		Tangent = tangent;
	}

	public ShapeVertex(in Vector4 position, in Vector3 normal, in Colour colour, in Vector2 texcoord, in Vector4 tangent)
	{
		Position = position;
		Normal = normal;
		Colour = colour;
		Texcoord = texcoord;
		Tangent = tangent;
	}

	public ShapeVertex(in Vector4 position, in Vector3 normal, in Colour colour, in Vector2 texcoord)
	{
		Position = position;
		Normal = normal;
		Colour = colour;
		Texcoord = texcoord;
		Tangent = new Vector4(normal, 0f);
	}

	public ShapeVertex(in Vector4 position, in Vector3 normal, in Colour colour)
	{
		Position = position;
		Normal = normal;
		Colour = colour;
		Texcoord = Vector2.Zero;
		Tangent = new Vector4(normal, 0f);
	}

	public ShapeVertex(in Vector4 position, in Vector2 texcoord)
	{
		Position = position;
		Normal = Vector3.UnitZ;
		Colour = Colour.White;
		Texcoord = texcoord;
		Tangent = Vector4.UnitX;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool Equals(ShapeVertex other)
	{
		if (other.Position == Position && other.Normal == Normal && other.Colour == Colour && other.Texcoord == Texcoord)
		{
			return other.Tangent == Tangent;
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override bool Equals(object obj)
	{
		if (obj is ShapeVertex other)
		{
			return Equals(other);
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public override int GetHashCode()
	{
		return HashCode.Combine(Position, Normal, Colour, Texcoord, Tangent);
	}

	public override string ToString()
	{
		return $"{Position} : {Normal} : {Colour}";
	}
}
