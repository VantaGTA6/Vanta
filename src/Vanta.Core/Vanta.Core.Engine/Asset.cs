using System;
using System.Numerics;
using Vanta.Core.Editor;

namespace Vanta.Core.Engine;

public class Asset : BaseObject
{
	public Level Level;

	public Piece Piece;

	public bool DelayLoad;

	public bool LoadRequested;

	public static Asset[] BaseAssets = new Asset[8]
	{
		CreateShapeAsset(Shape.CreateCube()),
		CreateShapeAsset(Shape.CreateSphere()),
		CreateShapeAsset(Shape.CreateCylinder(4, invert: false, 0.25f, 1f, recenter: true)),
		CreateShapeAsset(Shape.CreateCapsule(4, invert: false, 0.5f, 1f, recenter: true)),
		CreateShapeAsset(Shape.CreateCone(4, invert: false, 0.5f, 1f)),
		CreateShapeAsset(Shape.CreateTorus()),
		CreateShapeAsset(Shape.CreateArrow(16, 16, invert: false, 1f, 0.2f, 0.4f, 0.4f)),
		CreateShapeAsset(Shape.CreateTriPrism(Vector3.One))
	};

	public virtual Entity CreateEntity()
	{
		if (Piece != null)
		{
			return new Entity(Piece);
		}
		return null;
	}

	/// <summary>Starts placing the asset with the level's own tool; false to use the general one.</summary>
	public virtual bool BeginPlacement(EditorScene editor) => false;

	public virtual void DelayLoadPiece()
	{
		LoadRequested = true;
	}

	public virtual void LoadPiece()
	{
	}

	public virtual void UnloadPiece()
	{
		Piece = null;
		LoadRequested = false;
	}

	private static Asset CreateShapeAsset(Shape s)
	{
		return new Asset
		{
			Name = s.Name,
			Piece = new Piece(s)
		};
	}

	public static Asset GetBaseAsset(string name)
	{
		if (BaseAssets == null)
		{
			return null;
		}
		Asset[] baseAssets = BaseAssets;
		foreach (Asset asset in baseAssets)
		{
			if (string.Compare(asset.Name, name, StringComparison.InvariantCultureIgnoreCase) == 0)
			{
				return asset;
			}
		}
		if (BaseAssets.Length == 0)
		{
			return null;
		}
		return BaseAssets[0];
	}
}
