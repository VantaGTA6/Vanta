using System;
using System.Numerics;

namespace Vanta.Core.Engine;

public class PlayerItem
{
	public PlayerItemType Type;

	public string ID;

	public string Name;

	public string Category;

	public string Description;

	public decimal Amount;

	public int Count;

	public int QuantityType;

	public bool Enabled;

	public bool CanToggle;

	public bool ActivateOnSelect;

	public bool ActivateIndependent;

	public Action ActivateAction;

	public Action DeactivateAction;

	public Action UpdateAction;

	public Piece HandItem;

	public Piece IconPiece;

	public float IconPieceRotation;

	public Vector3 IconPieceViewRotation;

	public Vector3 IconPieceLightDirection;

	public Texture IconTexture;
}
