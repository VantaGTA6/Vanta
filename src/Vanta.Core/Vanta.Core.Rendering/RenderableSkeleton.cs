using System.Collections.Generic;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using SharpDX;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableSkeleton
{
	public Skeleton Skeleton;

	public SkeletonRig Rig;

	public Matrix3x4[] RigData;

	public int RigIndex;

	public Buffer Buffer;

	public Buffer ClothBuffer;

	public uint BoneDataSize;

	public uint ClothDataSize;

	public uint TotalDataSize;

	public void Init(Skeleton skeleton)
	{
		Skeleton = skeleton;
		BoneDataSize = (uint)((Skeleton.BoneTransforms?.Length ?? 256) * 48);
		TotalDataSize = BoneDataSize;
	}

	public void Init(SkeletonRig rig)
	{
		Rig = rig;
		BoneDataSize = (uint)((Rig.BoneIndexes?.Length ?? Rig.Skeleton?.SkinTransforms?.Length ?? 256) * 48);
		if (Rig.ClothVertices != null)
		{
			ClothDataSize = (uint)(Rig.ClothVertices.Length * 16);
		}
		TotalDataSize = BoneDataSize + ClothDataSize;
	}

	public void Load(Device d)
	{
		if (Skeleton != null)
		{
			Matrix3x4[] boneTransforms = Skeleton.BoneTransforms;
			if (boneTransforms != null && boneTransforms.Length != 0)
			{
				Buffer = Buffer.Create(d, BindFlags.ConstantBuffer, boneTransforms, (int)BoneDataSize, ResourceUsage.Dynamic, CpuAccessFlags.Write);
			}
		}
		else
		{
			if (Rig == null)
			{
				return;
			}
			if (Rig.BoneIndexes == null)
			{
				Matrix3x4[] array = ((!Rig.IsSkin) ? Rig.Skeleton?.BoneTransforms : Rig.Skeleton?.SkinTransforms);
				if (array != null && array.Length != 0)
				{
					Buffer = Buffer.Create(d, BindFlags.ConstantBuffer, array, (int)BoneDataSize, ResourceUsage.Dynamic, CpuAccessFlags.Write);
					RigData = array;
				}
			}
			else
			{
				Matrix3x4[] array2 = ((!Rig.IsSkin) ? Rig.Skeleton?.BoneTransforms : Rig.Skeleton?.SkinTransforms);
				int num = Rig.BoneIndexes.Length;
				Matrix3x4[] array3 = ((num > 0) ? new Matrix3x4[num] : null);
				if (array2 != null)
				{
					for (int i = 0; i < num; i++)
					{
						int num2 = Rig.BoneIndexes[i];
						array3[i] = ((num2 >= 0 && num2 < array2.Length) ? array2[num2] : Matrix3x4.Identity);
					}
				}
				if (array3 != null)
				{
					Buffer = Buffer.Create(d, BindFlags.ConstantBuffer, array3, (int)BoneDataSize, ResourceUsage.Dynamic, CpuAccessFlags.Write);
					RigData = array3;
				}
			}
			if (Rig.ClothVertices != null)
			{
				ClothBuffer = Buffer.Create(d, BindFlags.ConstantBuffer, Rig.ClothVertices, (int)ClothDataSize, ResourceUsage.Dynamic, CpuAccessFlags.Write);
			}
		}
	}

	public void Unload()
	{
		if (Buffer != null)
		{
			Buffer.Dispose();
			Buffer = null;
		}
		if (ClothBuffer != null)
		{
			ClothBuffer.Dispose();
			ClothBuffer = null;
		}
	}

	public void Update(Renderer renderer, Skeleton source = null)
	{
		if (Buffer == null)
		{
			return;
		}
		Skeleton skeleton = source ?? Skeleton ?? Rig?.Skeleton;
		if (skeleton == null || (!skeleton.AnimateRenderables && !skeleton.UpdateThisFrame))
		{
			return;
		}
		DeviceContext deviceContext = renderer.DeviceContext;
		if (Skeleton != null)
		{
			renderer.UpdatedSkeletons.Add(skeleton);
			Matrix3x4[] boneTransforms = skeleton.BoneTransforms;
			if (boneTransforms != null && boneTransforms.Length != 0)
			{
				SharpDX.Utilities.Write(deviceContext.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, boneTransforms, 0, boneTransforms.Length);
				deviceContext.UnmapSubresource(Buffer, 0);
			}
		}
		else
		{
			if (Rig == null)
			{
				return;
			}
			if (RigData != null)
			{
				if (Rig.BoneIndexes == null)
				{
					Matrix3x4[] array = (Rig.IsSkin ? skeleton.SkinTransforms : skeleton.BoneTransforms);
					if (array != null && array.Length != 0)
					{
						SharpDX.Utilities.Write(deviceContext.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, array, 0, array.Length);
						deviceContext.UnmapSubresource(Buffer, 0);
					}
				}
				else
				{
					Matrix3x4[] array2 = (Rig.IsSkin ? skeleton.SkinTransforms : skeleton.BoneTransforms);
					int num = Rig.BoneIndexes.Length;
					HashSet<int> disableBoneIndexes = Rig.DisableBoneIndexes;
					Matrix3x4[] rigData = RigData;
					if (array2 != null && array2.Length != 0)
					{
						for (int i = 0; i < num; i++)
						{
							int num2 = Rig.BoneIndexes[i];
							if (disableBoneIndexes != null && disableBoneIndexes.Contains(num2))
							{
								rigData[i] = default;
							}
							else
							{
								rigData[i] = ((num2 >= 0 && num2 < array2.Length) ? array2[num2] : Matrix3x4.Identity);
							}
						}
						SharpDX.Utilities.Write(deviceContext.MapSubresource(Buffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, rigData, 0, rigData.Length);
						deviceContext.UnmapSubresource(Buffer, 0);
					}
				}
			}
			if (Rig.ClothVertices != null && ClothBuffer != null)
			{
				Vector4[] clothVertices = Rig.ClothVertices;
				if (clothVertices.Length != 0)
				{
					SharpDX.Utilities.Write(deviceContext.MapSubresource(ClothBuffer, 0, MapMode.WriteDiscard, MapFlags.None).DataPointer, clothVertices, 0, clothVertices.Length);
					deviceContext.UnmapSubresource(ClothBuffer, 0);
				}
			}
		}
	}
}
