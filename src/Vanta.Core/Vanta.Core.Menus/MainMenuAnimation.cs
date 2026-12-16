using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuAnimation : UIAnim
{
	public MainMenu Menu;

	public MainMenuAnimation(MainMenu menu)
		: base(menu)
	{
		Menu = menu;
	}

	public override void Update()
	{
	}
}
