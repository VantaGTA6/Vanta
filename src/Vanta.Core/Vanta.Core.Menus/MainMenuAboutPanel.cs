using Vanta.Core.Numerics;
using Vanta.Core.UI;
using Vanta.Core.Utilities;

namespace Vanta.Core.Menus;

public class MainMenuAboutPanel : MainMenuPanel
{
	public MainMenuAboutPanel()
		: base("Vanta - Modding Toolkit")
	{
		CreateBackButton();
		UITextScrollbox uITextScrollbox = new UITextScrollbox(1600f, 750f);
		uITextScrollbox.SetDesignPosition(20f, 90f);
		uITextScrollbox.Anchor = UIAnchor.LeftFrac | UIAnchor.RightFrac | UIAnchor.TopFrac | UIAnchor.BottomFrac;
		Add(uITextScrollbox);
		uITextScrollbox.TextAlign = UITextAlign.Center;
		uITextScrollbox.TextColour = new ColourF(1f, 0.35f, 0.85f, 1f);
		uITextScrollbox.AddText("Vanta - Modding Toolkit for GTA VI\r\nby zking0d");
		uITextScrollbox.TextColour = Colour.White;
		uITextScrollbox.AddText("Vanta is a modding toolkit for GTA VI, released under the GPL-3.0 licence.\r\nGTA VI formats come from SixNG by holdmysocks (GPL-3.0) and the VIctory project (GPL-3.0).");
	}
}
