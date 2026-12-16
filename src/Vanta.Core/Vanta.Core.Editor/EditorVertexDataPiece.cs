using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class EditorVertexDataPiece : Piece
{
	public Piece SourcePiece;

	public EditorVertexDataPiece(Piece source, EditorVertexDataMode mode, int semanticIndex, bool wireframe)
	{
		if (source == null)
		{
			return;
		}
		SourcePiece = source;
		PieceLod[] lods = source.Lods;
		if (lods == null)
		{
			return;
		}
		PieceLod[] array = new PieceLod[lods.Length];
		for (int i = 0; i < lods.Length; i++)
		{
			PieceLod pieceLod = lods[i];
			if (pieceLod == null)
			{
				continue;
			}
			Model[] models = pieceLod.Models;
			if (models == null)
			{
				continue;
			}
			Model[] array2 = new Model[models.Length];
			PieceLod pieceLod2 = new PieceLod
			{
				LodDist = pieceLod.LodDist,
				Models = array2
			};
			array[i] = pieceLod2;
			for (int j = 0; j < models.Length; j++)
			{
				Model model = models[j];
				if (model == null)
				{
					continue;
				}
				Mesh[] meshes = model.Meshes;
				if (meshes == null)
				{
					continue;
				}
				Mesh[] array3 = new Mesh[meshes.Length];
				Model model2 = new Model
				{
					RenderInMainView = model.RenderInMainView,
					RenderInShadowView = model.RenderInShadowView,
					RenderInEnvmapView = model.RenderInEnvmapView,
					Meshes = array3,
					Batch = model.Batch,
					Rig = model.Rig
				};
				array2[j] = model2;
				for (int k = 0; k < meshes.Length; k++)
				{
					Mesh mesh = meshes[k];
					if (mesh != null)
					{
						EditorVertexDataMesh editorVertexDataMesh = new EditorVertexDataMesh(mesh, mode, semanticIndex, wireframe);
						array3[k] = editorVertexDataMesh;
					}
				}
			}
		}
		Lods = array;
		MetersPerUnit = source.MetersPerUnit;
		BoundingBox = source.BoundingBox;
		BoundingSphere = source.BoundingSphere;
		Skeleton = source.Skeleton;
		Enabled = source.Enabled;
		UpdateAllModels();
	}
}
