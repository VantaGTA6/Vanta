using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Rendering;

public struct RenderableInst
{
	public Entity EntityRef;

	public RenderablePiece Piece;

	public RenderableEntity Entity;

	public Matrix4x4 RelInvMatrix;

	public Matrix4x4 WorldMatrix;

	public Matrix4x4 WorldViewMatrix;

	public Matrix4x4 WorldViewProjMatrix;

	public uint LodLevel;

	public int Projection;

	public bool IsStreamed;

	public bool AllOk;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateWorldMatrix(SceneViewProjection vproj)
	{
		Entity entityRef = EntityRef;
		WorldMatrix = entityRef.WorldTransform;
		if (vproj.Level.Use64bitCoords)
		{
			SceneViewProjection childProjection = vproj.ChildProjection;
			if (childProjection != null && entityRef == childProjection.Level)
			{
				Vector3D a = entityRef.Orientation.Multiply(childProjection.Params.Position64.ToVector3D());
				float num = (0f - childProjection.Level.MetersPerUnit) * vproj.Level.UnitsPerMeter;
				WorldMatrix.Translation = (a * (double)num).ToVector3();
			}
			else if (vproj.IsSubProjection)
			{
				WorldMatrix.Translation = (entityRef.Position64.ToVector3D() - new Vector3D(in vproj.Params.Position)).ToVector3();
			}
			else
			{
				WorldMatrix.Translation = (entityRef.Position64 - vproj.Params.Position64).ToVector3();
			}
		}
		else if (entityRef.Batch != null || entityRef.BatchLod != null)
		{
			WorldMatrix.Translation = -vproj.Params.Position;
		}
		else
		{
			WorldMatrix.Translation -= vproj.Params.Position;
		}
		RelInvMatrix = vproj.Params.RelInvMatrix;
		RelInvMatrix.Translation = entityRef.Position;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateViewProjMatrices(RenderableSceneViewProjection proj)
	{
		WorldViewMatrix = Matrix4x4.Multiply(WorldMatrix, proj.Params.ViewMatrix);
		WorldViewProjMatrix = Matrix4x4.Multiply(WorldMatrix, proj.Params.ViewProjMatrix);
	}

	public override string ToString()
	{
		return "Piece: " + (Piece?.ToString() ?? "(none)");
	}
}
