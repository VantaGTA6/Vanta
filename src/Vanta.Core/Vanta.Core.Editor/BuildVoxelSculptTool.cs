using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public class BuildVoxelSculptTool : BuildBrushTool
{
	public BuildVoxelSculptTool(BuildSystem bs)
		: base(bs, "VoxelSculpt", "Voxel Sculpt", "WORK IN PROGRESS: \nRaise or lower a voxel surface")
	{
		IconTexture = Player.GetHotbarIcon("HotbarDig");
		AutomaticUseTime = 0.01f;
		BrushRadiusOptions = null;
		BrushMinRadius = 0.5f;
		BrushMaxRadius = 10f;
		BrushRadiusStep = 1.2f;
		InputHints = new (string, string)[4]
		{
			("ToolModeUp", "Increase brush radius"),
			("ToolModeDown", "Decrease brush radius"),
			("Fire", "Remove voxels"),
			("Fire2", "Add voxels")
		};
	}

	public override void Use(int type)
	{
		if (HitSomething || ShowPreviewWhenNoHit)
		{
			VoxelWorld voxelWorld = BuildSystem?.EnsureVoxelWorld();
			if (voxelWorld != null)
			{
				float num = 0.5f;
				VoxelWorldEdit e = new VoxelWorldEdit
				{
					Flags = VoxelWorldEditFlags.Values,
					Type = VoxelWorldEditType.Sculpt,
					Position = new Vector3D(in HitPosition),
					Normal = HitNormal,
					Radius = BrushRadius,
					Amount = ((type == 0) ? (0f - num) : num),
					Falloff = 1f,
					Colour = Colour.White,
					MaterialWeights = new Colour(0, 0, 0, 0),
					MaterialIndices = new Colour(0, 0, 0, 0)
				};
				voxelWorld.EnqueueEdit(in e);
			}
		}
	}
}
