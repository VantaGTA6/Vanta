using System.Runtime.CompilerServices;
using Vanta.Core.Engine;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderablePiece : Renderable<Piece>
{
	public RenderableMesh[] AllMeshes;

	public RenderableModel[][] Models;

	public RenderableSkeleton Skeleton;

	public RenderableSkeleton[] AllRigs;

	public RenderableBatch[] AllBatches;

	public override void Init(Piece p)
	{
		Item = p;
		uint num = 0u;
		int num2 = 0;
		int num3 = 0;
		int num4 = 0;
		if (p.Lods != null)
		{
			int num5 = p.Lods.Length;
			for (int i = 0; i < num5; i++)
			{
				PieceLod pieceLod = p.Lods[i];
				if (pieceLod == null || pieceLod.Models == null)
				{
					continue;
				}
				int num6 = pieceLod.Models.Length;
				for (int j = 0; j < num6; j++)
				{
					Model model = pieceLod.Models[j];
					if (model == null)
					{
						continue;
					}
					if (model.Rig != null)
					{
						num3++;
					}
					if (model.Batch != null)
					{
						num4++;
					}
					Mesh[] meshes = model.Meshes;
					if (meshes == null)
					{
						continue;
					}
					int num7 = meshes.Length;
					for (int k = 0; k < num7; k++)
					{
						Mesh mesh = meshes[k];
						if (mesh != null)
						{
							num2++;
							if (mesh.Rig != null)
							{
								num3++;
							}
						}
					}
				}
			}
			RenderableMesh[] array = ((num2 > 0) ? new RenderableMesh[num2] : null);
			RenderableSkeleton[] array2 = ((num3 > 0) ? new RenderableSkeleton[num3] : null);
			RenderableBatch[] array3 = ((num4 > 0) ? new RenderableBatch[num4] : null);
			num2 = 0;
			num3 = 0;
			num4 = 0;
			Models = new RenderableModel[num5][];
			for (int l = 0; l < num5; l++)
			{
				PieceLod pieceLod2 = p.Lods[l];
				if (pieceLod2 == null || pieceLod2.Models == null)
				{
					continue;
				}
				int num8 = pieceLod2.Models.Length;
				RenderableModel[] array4 = new RenderableModel[num8];
				for (int m = 0; m < num8; m++)
				{
					Model model2 = pieceLod2.Models[m];
					if (model2 == null)
					{
						continue;
					}
					RenderableModel renderableModel = new RenderableModel();
					renderableModel.Init(this, model2);
					array4[m] = renderableModel;
					num += renderableModel.DataSize;
					if (renderableModel.Rig != null)
					{
						renderableModel.Rig.RigIndex = num3;
						array2[num3] = renderableModel.Rig;
						num3++;
					}
					if (renderableModel.Batch != null)
					{
						array3[num4] = renderableModel.Batch;
						num4++;
					}
					Mesh[] meshes2 = model2.Meshes;
					if (meshes2 == null)
					{
						continue;
					}
					int num9 = meshes2.Length;
					for (int n = 0; n < num9; n++)
					{
						RenderableMesh renderableMesh = renderableModel.Meshes[n];
						if (renderableMesh != null)
						{
							array[num2] = renderableMesh;
							num2++;
							if (renderableMesh.Rig != null)
							{
								renderableMesh.Rig.RigIndex = num3;
								array2[num3] = renderableMesh.Rig;
								num3++;
							}
						}
					}
				}
				Models[l] = array4;
			}
			AllMeshes = array;
			AllRigs = array2;
			AllBatches = array3;
		}
		if (p.Skeleton != null)
		{
			Skeleton = new RenderableSkeleton();
			Skeleton.Init(p.Skeleton);
			num += Skeleton.TotalDataSize;
		}
		DataSize = num;
	}

	public override void Load(Device d)
	{
		if (Models != null)
		{
			for (int i = 0; i < Models.Length; i++)
			{
				RenderableModel[] array = Models[i];
				if (array != null)
				{
					for (int j = 0; j < array.Length; j++)
					{
						array[j]?.Load(d);
					}
				}
			}
		}
		if (Skeleton != null)
		{
			Skeleton.Load(d);
		}
	}

	public override void Unload()
	{
		if (Models != null)
		{
			for (int i = 0; i < Models.Length; i++)
			{
				RenderableModel[] array = Models[i];
				if (array != null)
				{
					for (int j = 0; j < array.Length; j++)
					{
						array[j]?.Unload();
					}
				}
			}
		}
		if (Skeleton != null)
		{
			Skeleton.Unload();
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateBatches(Device device)
	{
		if (AllBatches == null)
		{
			return;
		}
		for (int i = 0; i < AllBatches.Length; i++)
		{
			RenderableBatch renderableBatch = AllBatches[i];
			ModelBatch modelBatch = renderableBatch.ModelBatch;
			if (modelBatch.UpdateThisFrame)
			{
				modelBatch.UpdateThisFrame = false;
				renderableBatch.Unload();
				renderableBatch.Init(modelBatch);
				renderableBatch.Load(device);
			}
		}
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateSkeleton(Renderer renderer)
	{
		if (Skeleton != null)
		{
			Skeleton.Update(renderer);
		}
		if (AllRigs != null)
		{
			for (int i = 0; i < AllRigs.Length; i++)
			{
				AllRigs[i].Update(renderer);
			}
		}
	}

	public override string ToString()
	{
		return $"{AllMeshes?.Length ?? 0} renderable meshes";
	}
}
