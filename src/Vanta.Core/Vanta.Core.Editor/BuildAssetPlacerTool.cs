using System;
using System.Linq;
using System.Numerics;
using Vanta.Core.Engine;
using Vanta.Core.Numerics;

namespace Vanta.Core.Editor;

public class BuildAssetPlacerTool : BuildRayTool
{
	public Asset Asset;

	public float NoHitMult = 3f;

	public (string, string)[] PlaceHints = new (string, string)[4]
	{
		("ToolRotateLeft,ToolRotateRight", "Rotate"),
		("Fire", "Place item"),
		("Fire2", "Cancel"),
		("", "Create in: [Current Level]")
	};

	public (string, string)[] CantPlaceHints = new (string, string)[2]
	{
		("Fire2", "Cancel"),
		("", "Unable to place asset: Please select a valid container.")
	};

	public bool CanSpawn
	{
		get
		{
			if (!HitSomething)
			{
				return Player?.UI?.MenuVisible != true;
			}
			return true;
		}
	}

	public BuildAssetPlacerTool(BuildSystem bs)
		: base(bs, "BuildAssetPlacer", "Place Assets", "Select an asset and place it into the Build World")
	{
		CanAim = false;
		EnableAxisAlign = true;
		ShowPreviewWhenNoHit = true;
		AutoEnableSnapping = true;
		EnableRotating = true;
		InputHints = CantPlaceHints;
	}

	public void SetAsset(Asset asset)
	{
		Asset = asset;
		UpdatePreview();
	}

	public override void Reset()
	{
		Asset = null;
		base.Reset();
	}

	public override void Use(int type)
	{
		if (CanSpawn)
		{
			if (type == 0)
			{
				Spawn();
			}
			if (type == 1)
			{
				Player?.ActivateItem(this);
			}
		}
	}

	public override void EditorUpdate(float elapsed)
	{
		base.EditorUpdate(elapsed);
		UpdateInputHints(GetInputHints());
	}

	protected override void CreatePreview()
	{
		Preview = new Entity();
		Preview.DisableMouseSelect = true;
	}

	protected override void UpdatePreview()
	{
		if (Preview != null)
		{
			Piece piece = Asset?.Piece;
			Preview.SetPiece(piece);
			if (piece != null)
			{
				BoundingBox boundingBox = piece.BoundingBox;
				Vector3 size = boundingBox.Size;
				float z = boundingBox.Minimum.Z;
				RayNoHitDist = size.Length() * NoHitMult;
				SnapOffset = new Vector3(size.X * 0.5f, size.Y * 0.5f, 0f - z);
				SnapDistance = Math.Max(size.X, size.Y) * 1f;
			}
		}
	}

	public void Spawn()
	{
		BaseObject createContainer = BuildSystem.CreateContainer;
		if (createContainer == null)
		{
			return;
		}
		string typestr = "Entity";
		BaseCreateType[] createTypes = createContainer.GetCreateTypes();
		if (createTypes != null)
		{
			BaseCreateType type = createTypes.FirstOrDefault((BaseCreateType t) => t.Name == typestr);
			if (!(type.Name != typestr))
			{
				BaseCreateArgs args = new BaseCreateArgs
				{
					Type = type,
					AssetName = Asset?.Name,
					Transform = new Transform(in HitPosition, in HitOrientation)
				};
				BuildSystem.Editor.CreateObject(createContainer, in args);
			}
		}
	}

	public void CreateContainerChanged()
	{
		BaseObject createContainer = BuildSystem.CreateContainer;
		if (createContainer != null)
		{
			PlaceHints[3] = ("", "Create in: " + createContainer.Name);
		}
		UpdateInputHints(GetInputHints(), force: true);
	}

	private (string, string)[] GetInputHints()
	{
		if (!CanSpawn)
		{
			return null;
		}
		if (BuildSystem.CreateContainer != null)
		{
			return PlaceHints;
		}
		return CantPlaceHints;
	}
}
