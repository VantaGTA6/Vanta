using System;
using System.Numerics;
using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class BuildBoxTool : BuildRayTool
{
	public enum BoxToolMode
	{
		Place,
		Delete
	}

	public BoxToolMode Mode;

	public int PlaceDimension;

	public BuildEntity TargetEntity;

	public BuildBoxNode TargetNode;

	public BuildBoxNode PreviewBox;

	public float BoxSize = 0.5f;

	public float BoxSnapFrac = 1f;

	public float BoxNoHitMult = 8f;

	public float[] BoxSizeOptions = new float[8] { 0.1f, 0.2f, 0.3f, 0.5f, 0.7f, 1f, 2f, 3f };

	public (string, string)[] PlaceBoxHints = new (string, string)[3]
	{
		("ToolRotateLeft,ToolRotateRight", "Rotate"),
		("ToolModeUp", "Increase box size"),
		("ToolModeDown", "Decrease box size")
	};

	public BuildBoxTool(BuildSystem bs)
		: base(bs, "BuildBox", "Build Box", "WORK IN PROGRESS: \nBuild more complex shapes with boxes")
	{
		IconTexture = Player.GetHotbarIcon("HotbarBox");
		EnableAxisAlign = true;
		ShowPreviewWhenNoHit = true;
		AutoEnableSnapping = true;
		EnableRotating = true;
		InputHints = PlaceBoxHints;
		SetBoxSize(BoxSize);
	}

	public override void Reset()
	{
		PreviewBox = null;
		Mode = BoxToolMode.Place;
		PlaceDimension = 0;
		base.Reset();
	}

	public override void Use(int type)
	{
		if (Mode != BoxToolMode.Place)
		{
			_ = 1;
		}
		else
		{
			PlaceModeUse(type);
		}
	}

	public override void Reload(int type)
	{
		if (Mode != BoxToolMode.Place)
		{
			_ = 1;
		}
		else
		{
			PlaceModeReload(type);
		}
	}

	public override void Update(float elapsed)
	{
		base.Update(elapsed);
	}

	public override void EditorUpdate(float elapsed)
	{
		switch (Mode)
		{
		case BoxToolMode.Place:
			PlaceModeUpdate(elapsed);
			break;
		}
		base.EditorUpdate(elapsed);
	}

	private void PlaceModeUpdate(float elapsed)
	{
		InputManager input = Player.Input;
		if (input != null)
		{
			if (input.IsOverrideButtonJustPressed("ToolModeUp"))
			{
				ChangeBoxSize(dirUp: true);
			}
			if (input.IsOverrideButtonJustPressed("ToolModeDown"))
			{
				ChangeBoxSize(dirUp: false);
			}
		}
	}

	private void PlaceModeReload(int type)
	{
	}

	private void PlaceModeUse(int type)
	{
		BuildBoxNode buildBoxNode = TargetNode;
		BuildEntity buildEntity = buildBoxNode?.BuildEntity ?? TargetEntity;
		if (buildEntity == null)
		{
			buildEntity = BuildSystem.CreateBuildEntity(Preview.Position, Preview.Orientation);
		}
		if (buildBoxNode == null)
		{
			buildBoxNode = buildEntity.CreateBoxNode(BoxSize);
		}
		buildBoxNode.HasChanged = true;
		buildEntity.EnsurePiece();
	}

	protected override void CreatePreview()
	{
		BuildEntity buildEntity = (BuildEntity)(Preview = new BuildEntity(BuildSystem));
		Preview.DisableMouseSelect = true;
		PreviewBox = buildEntity.CreateBoxNode(BoxSize);
	}

	protected override void UpdatePreview()
	{
		(Preview as BuildEntity)?.EnsurePiece();
	}

	protected void ChangeBoxSize(bool dirUp)
	{
		int num = 0;
		for (int i = 0; i < BoxSizeOptions.Length && !(BoxSizeOptions[i] > BoxSize); i++)
		{
			num = i;
		}
		int num2 = Math.Max(0, Math.Min(BoxSizeOptions.Length - 1, num + (dirUp ? 1 : (-1))));
		SetBoxSize(BoxSizeOptions[num2]);
	}

	protected void SetBoxSize(float size)
	{
		BoxSize = size;
		RayNoHitDist = BoxSize * BoxNoHitMult;
		SnapOffset = new Vector3(BoxSize * 0.5f);
		SnapDistance = BoxSize * BoxSnapFrac;
		PreviewBox?.SetBoxSize(BoxSize);
		UpdatePreview();
	}
}
