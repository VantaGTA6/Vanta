using System.Numerics;

namespace Vanta.Core.Rendering;

public struct CSMShadowmapCascadeRenderData
{
	public Matrix4x4 Ortho;

	public Matrix4x4 Matrix;

	public Matrix4x4 MatrixInv;

	public float IntervalNear;

	public float IntervalFar;

	public float WorldUnitsPerTexel;

	public float WorldUnitsToCascadeUnits;
}
