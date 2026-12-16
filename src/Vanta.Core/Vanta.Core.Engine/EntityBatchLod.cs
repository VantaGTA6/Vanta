using System;
using System.Collections.Generic;

namespace Vanta.Core.Engine;

public class EntityBatchLod
{
	public byte[] Data;

	public EntityBatch Batch;

	public float LodDist;

	public int InstanceCount;

	public int InstanceCountPrev;

	public Entity RenderEntity;

	public List<int> CurrentCellIDs = new List<int>();

	public List<int> PreviousCellIDs = new List<int>();

	public bool CellsChangedFlag;

	public bool ForceUpdateFlag;

	public volatile bool UpdateRequired;

	public EntityBatchLod(EntityBatch b, float loddist)
	{
		Data = new byte[b.Data?.Length ?? 0];
		Batch = b;
		LodDist = loddist;
	}

	public void ReInit()
	{
		Data = new byte[Batch.Data?.Length ?? 0];
		InstanceCount = 0;
		InstanceCountPrev = 0;
		if (Batch.Grid != null)
		{
			int structureSize = Batch.StructureSize;
			for (int i = 0; i < CurrentCellIDs.Count; i++)
			{
				int num = CurrentCellIDs[i];
				EntityBatchGridCell entityBatchGridCell = Batch.Grid.Cells[num];
				if (entityBatchGridCell != null)
				{
					byte[] instData = entityBatchGridCell.InstData;
					Buffer.BlockCopy(instData, 0, Data, InstanceCount * structureSize, instData.Length);
					InstanceCount += entityBatchGridCell.Count;
				}
			}
		}
		if (RenderEntity != null)
		{
			RenderEntity.UpdateRenderable = true;
		}
		UpdateRequired = true;
	}

	public void BeginUpdate()
	{
		List<int> previousCellIDs = PreviousCellIDs;
		PreviousCellIDs = CurrentCellIDs;
		CurrentCellIDs = previousCellIDs;
		CurrentCellIDs.Clear();
		CellsChangedFlag = false;
		InstanceCountPrev = InstanceCount;
		InstanceCount = 0;
	}

	public void AddCellID(int cellID)
	{
		int count = CurrentCellIDs.Count;
		if (count >= PreviousCellIDs.Count || PreviousCellIDs[count] != cellID)
		{
			CellsChangedFlag = true;
		}
		CurrentCellIDs.Add(cellID);
	}

	public void EndUpdate()
	{
		if (CellsChangedFlag || ForceUpdateFlag || InstanceCount != InstanceCountPrev)
		{
			UpdateRequired = true;
			ForceUpdateFlag = false;
		}
	}
}
