using System.Collections.Generic;
using System.Numerics;

namespace Vanta.Core.Engine;

public class SkeletonRig
{
	public Skeleton Skeleton;

	public bool IsSkin;

	public int[] BoneIndexes;

	public HashSet<int> DisableBoneIndexes;

	public Vector4[] ClothVertices;

	public SkeletonRig(Skeleton skeleton, bool isSkin = false, int[] boneIndexes = null, Vector4[] clothVertices = null)
	{
		Skeleton = skeleton;
		IsSkin = isSkin;
		BoneIndexes = boneIndexes;
		ClothVertices = clothVertices;
	}
}
