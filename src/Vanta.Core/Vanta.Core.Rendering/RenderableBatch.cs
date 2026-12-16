using Vanta.Core.Engine;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableBatch : RenderableBuffer
{
	public ModelBatch ModelBatch;

	public EntityBatch Batch;

	public EntityBatchLod Lod;

	public void Init(ModelBatch batch)
	{
		ModelBatch = batch;
		if (batch?.Data != null)
		{
			StructSize = batch.StructureSize;
			StructLayout = batch.InstanceLayout;
			Capacity = batch.InstanceCount;
			Count = batch.InstanceCount;
			Data = batch.Data;
		}
	}

	public void Init(EntityBatch batch)
	{
		Batch = batch;
		if (batch?.Data != null)
		{
			StructSize = batch.StructureSize;
			StructLayout = batch.InstanceLayout;
			Capacity = batch.InstanceCount;
			Count = batch.InstanceCount;
			Data = batch.Data;
		}
	}

	public void Init(EntityBatchLod lod)
	{
		Lod = lod;
		Batch = Lod?.Batch;
		if (Batch != null)
		{
			StructSize = Batch.StructureSize;
			StructLayout = Batch.InstanceLayout;
			Capacity = Batch.InstanceCount;
			Count = 0;
			Data = null;
		}
	}

	public void Update(DeviceContext c)
	{
		if (Lod != null)
		{
			Update(c, Lod.Data, Lod.InstanceCount);
		}
		else if (Batch != null)
		{
			Update(c, Batch.Data, Batch.InstanceCount);
		}
		else if (ModelBatch != null)
		{
			Update(c, ModelBatch.Data, ModelBatch.InstanceCount);
		}
	}
}
