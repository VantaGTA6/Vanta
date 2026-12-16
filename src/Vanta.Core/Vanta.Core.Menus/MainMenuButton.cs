using System.Numerics;
using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuButton : UIButton
{
	public MainMenuButton(string text)
		: base(text)
	{
		SetDesignSize(200f, 29f);
		TextAlign = UITextAlign.Left;
		TextOffset = new Vector2(10f, 5f);
		TextShadow = true;
		TextShadowOffset = new Vector2(11f, 6f);
		TextShadowColour = new ColourF(0f, 0f, 0f, 0.2f);
	}
}
