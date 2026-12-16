using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class ModelBatch
{
	public Model Model;

	public byte[] Data;

	public int InstanceCount;

	public int InstanceLayout = 101;

	public int StructureSize = 64;

	public ModelBatchBVH BVH;

	public bool UpdateThisFrame;

	public ModelBatch(Model model, ModelBatchInstance[] insts)
	{
		Model = model;
		if (insts != null && insts.Length != 0)
		{
			InstanceCount = insts.Length;
			Data = BufferUtil.GetByteArray(insts);
		}
	}

	public void Update(ModelBatchInstance[] insts)
	{
		if (Data != null && insts != null)
		{
			if (insts.Length != InstanceCount)
			{
				Data = BufferUtil.GetByteArray(insts);
				InstanceCount = insts.Length;
			}
			else
			{
				BufferUtil.WriteArray(Data, 0, insts);
			}
			BuildBVH();
			UpdateThisFrame = true;
		}
	}

	public void EnsureBVH()
	{
		if (BVH == null)
		{
			BuildBVH();
		}
	}

	public void BuildBVH()
	{
		BVH = new ModelBatchBVH(this);
	}

	public bool RayIntersect(SceneRayIntersection ri)
	{
		if (InstanceLayout != 101)
		{
			return false;
		}
		if (BVH == null)
		{
			EnsureBVH();
		}
		if (BVH == null)
		{
			return false;
		}
		return BVH.RayIntersect(ri);
	}

	public BoundingBox GetDefaultBox()
	{
		BoundingBox result = default;
		Mesh[] array = Model?.Meshes;
		if (array != null && array.Length != 0)
		{
			result = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));
			for (int i = 0; i < array.Length; i++)
			{
				BoundingBox boundingBox = array[i].BoundingBox;
				result.Minimum = Vector3.Min(result.Minimum, boundingBox.Minimum);
				result.Maximum = Vector3.Max(result.Maximum, boundingBox.Maximum);
			}
		}
		return result;
	}

	public BoundingBox GetBounds()
	{
		BoundingBox defaultBox = GetDefaultBox();
		if (InstanceCount <= 0)
		{
			return defaultBox;
		}
		BoundingBox result = new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue));
		for (int i = 0; i < InstanceCount; i++)
		{
			BoundingBox bounds = GetInstance(i).GetBounds(defaultBox);
			result.Minimum = Vector3.Min(result.Minimum, bounds.Minimum);
			result.Maximum = Vector3.Max(result.Maximum, bounds.Maximum);
		}
		return result;
	}

	public Matrix4x4 GetInstanceTransform(int i)
	{
		if (InstanceLayout == 101)
		{
			return BufferUtil.ReadStruct<ModelBatchInstance>(Data, i * StructureSize).GetTransform();
		}
		return Matrix4x4.Identity;
	}

	public ModelBatchInstance GetInstance(int i)
	{
		return BufferUtil.ReadStruct<ModelBatchInstance>(Data, i * StructureSize);
	}
}
