using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Vanta.Core.Numerics;

namespace Vanta.Core.Engine;

public class EntityBatchGrid
{
	public int InstSize;

	public int SizeX;

	public int SizeY;

	public int LastX;

	public int LastY;

	public BoundingBox BoundingBox;

	public float CellSizeInit;

	public Vector3 CellSize;

	public EntityBatchGridCell[] Cells;

	public int[] InstCellIndex;

	public int[] InstIndexInCell;

	public EntityBatchGrid(int sizex, int sizey, float cellSize, BoundingBox box, Vector3[] positions, byte[] idata, int isize)
	{
		InstSize = isize;
		SizeX = sizex;
		SizeY = sizey;
		LastX = sizex - 1;
		LastY = sizey - 1;
		CellSizeInit = cellSize;
		BoundingBox = box;
		if (positions == null)
		{
			return;
		}
		CellSize = ((cellSize == 0f) ? (box.Size / new Vector3(sizex, sizey, 1f)) : new Vector3(cellSize));
		Cells = new EntityBatchGridCell[sizex * sizey];
		InstCellIndex = new int[positions.Length];
		InstIndexInCell = new int[positions.Length];
		for (int i = 0; i < positions.Length; i++)
		{
			int cellIndex = GetCellIndex(in positions[i]);
			EntityBatchGridCell entityBatchGridCell = Cells[cellIndex];
			if (entityBatchGridCell == null)
			{
				entityBatchGridCell = new EntityBatchGridCell();
				Cells[cellIndex] = entityBatchGridCell;
			}
			InstCellIndex[i] = cellIndex;
			InstIndexInCell[i] = entityBatchGridCell.Count;
			entityBatchGridCell.Add(i);
		}
		for (int j = 0; j < Cells.Length; j++)
		{
			Cells[j]?.Build(idata, isize);
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public int GetCellIndex(in Vector3 position)
	{
		Vector3 vector = Vector3.Max((position - BoundingBox.Minimum) / CellSize, Vector3.Zero);
		int num = Math.Min((int)vector.X, LastX);
		int num2 = Math.Min((int)vector.Y, LastY) * SizeX + num;
		if (num2 >= Cells.Length)
		{
			num2 = Cells.Length - 1;
		}
		if (num2 < 0)
		{
			num2 = 0;
		}
		return num2;
	}
}
