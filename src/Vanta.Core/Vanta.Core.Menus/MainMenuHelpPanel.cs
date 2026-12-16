using Vanta.Core.Numerics;
using Vanta.Core.UI;

namespace Vanta.Core.Menus;

public class MainMenuHelpPanel : MainMenuPanel
{
	public MainMenuHelpPanel()
		: base("Help / Quick Start")
	{
		CreateBackButton();
		UITextScrollbox uITextScrollbox = new UITextScrollbox(1600f, 750f);
		uITextScrollbox.SetDesignPosition(20f, 90f);
		uITextScrollbox.Anchor = UIAnchor.LeftFrac | UIAnchor.RightFrac | UIAnchor.TopFrac | UIAnchor.BottomFrac;
		Add(uITextScrollbox);
		uITextScrollbox.TextAlign = UITextAlign.Center;
		uITextScrollbox.TextColour = new ColourF(0.5f, 1f, 0f, 1f);
		uITextScrollbox.TextShadow = true;
		uITextScrollbox.AddText("Vanta is a constant work in progress, and as such many features are temporary and/or incomplete.");
		uITextScrollbox.TextColour = Colour.White;
		uITextScrollbox.AddText("Join the Vanta Discord server for help, discussion and updates!");
		uITextScrollbox.AddText("Default controls:\r\nT - Show/hide Toolbar\r\nI - Show/hide Information panel\r\nEsc - Show/Hide main menu\r\nTab - Show/hide left menu\r\nW/A/S/D - Movement\r\nMouse wheel - Change movement speed\r\nAlt - Toggle mouse cursor\r\nC - Toggle mouse select\r\nLeft mouse (drag) - Rotate view (when mouse cursor visible)\r\nRight mouse (drag) - Change time of day\r\nRight mouse (click) - Select highlighted object\r\nMiddle mouse (click) - Toggle character mode\r\n\r\nWhile in character mode, Vanta allows walking around in physics-enabled levels as a player would in a game.\r\n\r\nSpace - Jump\r\nShift - Sprint/Boost\r\nLeft mouse (click) - Fire random projectile\r\nE - Pick up/drop targeted object\r\nE - Enter/exit targeted vehicle\r\n1 - Spawn a vehicle\r\n2 - Reset current vehicle");
	}
}
