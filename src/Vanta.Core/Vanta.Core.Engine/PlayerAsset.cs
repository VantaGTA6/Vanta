namespace Vanta.Core.Engine;

public class PlayerAsset : PlayerItem
{
	public Asset Asset;

	public PlayerAsset(string name, Asset asset)
	{
		Type = PlayerItemType.Asset;
		ID = "asset:" + name;
		Name = name;
		Category = "Asset";
		Asset = asset;
		IconPiece = asset?.Piece;
	}
}
