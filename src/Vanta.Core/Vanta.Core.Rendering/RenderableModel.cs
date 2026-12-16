using Vanta.Core.Engine;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableModel
{
	public Model Model;

	public RenderablePiece Piece;

	public RenderableMesh[] Meshes;

	public RenderableBatch Batch;

	public RenderableSkeleton Rig;

	public uint DataSize;

	public void Init(RenderablePiece p, Model m)
	{
		Model = m;
		Piece = p;
		uint num = 0u;
		if (m.Meshes != null)
		{
			int num2 = m.Meshes.Length;
			Meshes = new RenderableMesh[num2];
			for (int i = 0; i < num2; i++)
			{
				RenderableMesh renderableMesh = new RenderableMesh();
				renderableMesh.Init(this, m.Meshes[i]);
				Meshes[i] = renderableMesh;
				num += renderableMesh.TotalDataSize;
			}
		}
		if (m.Batch != null)
		{
			Batch = new RenderableBatch();
			Batch.Init(m.Batch);
			num += (uint)(m.Batch.Data?.Length ?? 0);
		}
		if (m.Rig != null)
		{
			Rig = new RenderableSkeleton();
			Rig.Init(m.Rig);
			num += Rig.TotalDataSize;
		}
		DataSize = num;
	}

	public void Load(Device d)
	{
		if (Meshes != null)
		{
			for (int i = 0; i < Meshes.Length; i++)
			{
				Meshes[i].Load(d);
			}
		}
		if (Batch != null)
		{
			Batch.Load(d);
		}
		if (Rig != null)
		{
			Rig.Load(d);
		}
	}

	public void Unload()
	{
		if (Meshes != null)
		{
			for (int i = 0; i < Meshes.Length; i++)
			{
				Meshes[i].Unload();
			}
		}
		if (Batch != null)
		{
			Batch.Unload();
		}
		if (Rig != null)
		{
			Rig.Unload();
		}
	}
}
