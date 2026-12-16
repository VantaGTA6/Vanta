using System.Numerics;

namespace Vanta.Core.Engine;

public class PlayerPrefab : PlayerItem
{
	public Prefab Prefab;

	public PlayerPrefab(string name, Prefab prefab, Entity preview)
	{
		Type = PlayerItemType.Prefab;
		ID = "prefab:" + name;
		Name = name;
		Category = "Prefab";
		Prefab = prefab;
		IconPiece = preview?.Piece;
		IconPieceRotation = prefab?.ThumbnailRotation ?? 0f;
		IconPieceViewRotation = new Vector3(2.3f, 0.35f, 0f);
		IconPieceLightDirection = new Vector3(0.2f, -0.1f, -0.2f);
	}
}
