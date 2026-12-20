using System.Runtime.CompilerServices;
using Vanta.Core.Engine;

namespace Vanta.Core.Rendering;

public struct RenderableMeshInst
{
	public RenderableInst Inst;

	public RenderableMesh Mesh;

	public RenderableLight Light;

	/// <summary>MSAA sample mask of a LOD dissolve, 0 when the mesh covers every sample.</summary>
	public uint FadeMask;

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableBatch GetInstanceBuffer()
	{
		RenderableEntity entity = Inst.Entity;
		if (entity != null)
		{
			if (entity.BatchLod != null)
			{
				return entity.BatchLod;
			}
			if (entity.Batch != null)
			{
				return entity.Batch;
			}
		}
		if (Mesh.Model != null)
		{
			return Mesh.Model.Batch;
		}
		return null;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public RenderableSkeleton GetSkeleton(bool pieceOnly = false)
	{
		if (pieceOnly)
		{
			return Inst.Entity?.Skeleton ?? Inst.Piece.Skeleton;
		}
		int num;
		switch (Mesh.RigMode)
		{
		default:
			return Inst.Entity?.Skeleton ?? Inst.Piece.Skeleton;
		case MeshRigMode.ModelRig:
			num = Mesh.Model?.Rig?.RigIndex ?? (-1);
			break;
		case MeshRigMode.MeshRig:
			num = Mesh.Rig?.RigIndex ?? (-1);
			break;
		}
		if (num < 0)
		{
			return null;
		}
		RenderableSkeleton[] array = Inst.Entity?.SkeletonRigs ?? Inst.Piece.AllRigs;
		if (array == null)
		{
			return null;
		}
		if (num >= array.Length)
		{
			return null;
		}
		return array[num];
	}
}
