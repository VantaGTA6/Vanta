using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class BuildDrawPoint : BaseObject
{
	public BuildDrawShape Shape;

	public BuildDrawPointType Type;

	public Vector3 Position;

	public Vector3 ArcCenter;

	public float ArcRadius;

	public float ArcAngle;

	public bool IsValid;
}
