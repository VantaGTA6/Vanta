using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class SideMenu : UIControl
{
	public SideMenuButtons Buttons;

	public SideMenu()
	{
		SetDesignSize(250f, 1080f);
		SetDesignPosition(0f, 0f);
		Anchor = UIAnchor.Left | UIAnchor.Top | UIAnchor.Bottom;
		Buttons = new SideMenuButtons();
		Buttons.SetDesignPosition(20f, 50f);
		Buttons.SetDesignSize(220f, 1000f);
		Buttons.Anchor = UIAnchor.All;
		Add(Buttons);
	}
}
