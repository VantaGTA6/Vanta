namespace Vanta.Core.Engine;

public class PlayerResource : PlayerItem
{
	public PlayerResource(string id, string name, string desc, Piece piece, Texture tex)
	{
		Type = PlayerItemType.Resource;
		ID = id;
		Name = name;
		Category = "Resource";
		Description = desc;
		IconTexture = tex;
		IconPiece = piece;
	}
}
