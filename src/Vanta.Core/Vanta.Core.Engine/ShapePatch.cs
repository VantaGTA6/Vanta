using System.Numerics;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public struct ShapePatch
{
	public Vector3 P11;

	public Vector3 P12;

	public Vector3 P13;

	public Vector3 P14;

	public Vector3 P21;

	public Vector3 P22;

	public Vector3 P23;

	public Vector3 P24;

	public Vector3 P31;

	public Vector3 P32;

	public Vector3 P33;

	public Vector3 P34;

	public Vector3 P41;

	public Vector3 P42;

	public Vector3 P43;

	public Vector3 P44;

	public Vector2 T1;

	public Vector2 T2;

	public Vector2 T3;

	public Vector2 T4;

	public Colour C1;

	public Colour C2;

	public Colour C3;

	public Colour C4;

	public Vector2 VC;

	public ShapePatchType Type;

	public ShapePatchFlags Flags;
}
