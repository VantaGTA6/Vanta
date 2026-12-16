namespace Vanta.Core.Engine;

public class VoxelWorldLodStitcher : Entity
{
	public VoxelWorldLodStitch[] Stitches;

	private static Piece DummyPiece = new Piece();

	public VoxelWorldLodStitcher(VoxelWorldLodStitch[] stitches)
	{
		Stitches = stitches;
		Piece = DummyPiece;
		RequireRenderThreadSync = true;
	}

	public override void RenderThreadSync()
	{
		Enabled = false;
		if (Stitches == null)
		{
			return;
		}
		VoxelWorldLodStitch[] stitches = Stitches;
		for (int i = 0; i < stitches.Length; i++)
		{
			VoxelWorldLodStitch voxelWorldLodStitch = stitches[i];
			VoxelWorldChunk chunk = voxelWorldLodStitch.Chunk;
			if (chunk != null)
			{
				chunk.EdgeFactorsPRender = voxelWorldLodStitch.EdgeFactorsP;
				chunk.EdgeFactorsNRender = voxelWorldLodStitch.EdgeFactorsN;
			}
		}
	}
}
