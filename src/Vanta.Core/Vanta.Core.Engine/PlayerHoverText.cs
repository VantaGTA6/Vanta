using System.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerHoverText : UIControl
{
	public Player Player;

	public PlayerUI PlayerUI;

	public UIText Label;

	public float XOffset = 20f;

	public float YOffset = -30f;

	public PlayerHoverText(PlayerUI ui)
	{
		Player = ui.Player;
		PlayerUI = ui;
		Visible = false;
		Label = new UIText();
		Label.TextAutoSize = true;
		Label.TextShadow = true;
		Add(Label);
	}

	public virtual void UpdateHoverText(string text)
	{
		InputManager inputManager = Player?.Input;
		Vector2 vector = Canvas.MousePosition;
		if (inputManager != null && !inputManager.MouseCursorVisible)
		{
			vector = new Vector2(Size.X, Size.Y) * 0.5f;
		}
		SetPosition(new Vector3(vector.X + XOffset, vector.Y + YOffset, 0.1f));
		if (string.IsNullOrEmpty(text))
		{
			Visible = false;
			return;
		}
		Visible = true;
		Label.SetText(text);
	}
}
