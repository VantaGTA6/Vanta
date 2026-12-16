using Vanta.Core.UI;

namespace Vanta.Core.Engine;

public class PlayerMainbarPage : UIControl, UITabPage
{
	public Player Player;

	public PlayerUI PlayerUI;

	public string TabText { get; set; }

	public int TabOrder { get; set; }

	public PlayerMainbarPage(PlayerUI ui, string tabText, int tabOrder)
	{
		Player = ui.Player;
		PlayerUI = ui;
		TabText = tabText;
		TabOrder = tabOrder;
		SetDesignSize(400f, 1040f);
		Anchor = UIAnchor.All;
	}
}
