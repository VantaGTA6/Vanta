namespace Vanta.Core.Engine;

public class PlayerAction : PlayerItem
{
	public PlayerAction(string id, string name, string desc, Piece piece, string iconName)
	{
		Type = PlayerItemType.Action;
		ID = id;
		Name = name;
		Category = "Action";
		Description = desc;
		IconTexture = ((iconName != null) ? Player.GetHotbarIcon(iconName) : null);
		IconPiece = piece;
	}
}
