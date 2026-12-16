using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerTool : PlayerItem
{
	public Player Player;

	public bool CanAim = true;

	public bool CanUseInEditorMode = true;

	public bool CanUseWhenMouseVisible;

	public bool NeedsReload;

	public bool NeedsCrosshair;

	public bool NeedsCrosshairWhenMouseVisible;

	public bool AutomaticUseMaxOncePerFrame;

	public float AutomaticUseTime;

	public float CurrentUseTimer;

	public (string, string)[] InputHints;

	public UIControl OptionsUI;

	public bool ForceOptionsUI;

	public PlayerTool(string id, string name, string desc, Piece piece, Texture tex)
	{
		Type = PlayerItemType.Tool;
		ID = id;
		Name = name;
		Category = "Tool";
		Description = desc;
		IconTexture = tex;
		IconPiece = piece;
	}

	public virtual void Equip(Player player)
	{
		Player = player;
	}

	public virtual void Unequip()
	{
		Player = null;
	}

	public virtual void Use(int type)
	{
	}

	public virtual void Stop(int type)
	{
	}

	public virtual void Reload(int type)
	{
	}

	public virtual void Update(float elapsed)
	{
	}

	protected void UpdateInputHints((string, string)[] hints, bool force = false)
	{
		if (InputHints != hints || force)
		{
			InputHints = hints;
			Player?.UI?.ToolInfo?.UpdateToolInputHints(this);
		}
	}
}
