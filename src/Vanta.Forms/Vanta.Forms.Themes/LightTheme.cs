using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

public class LightTheme : Theme
{
	public LightTheme()
	{
		Back = Color.FromArgb(243, 244, 247);
		WindowBack = Color.White;
		TextBack = Color.White;
		Fore = Color.FromArgb(27, 29, 34);
		Muted = Color.FromArgb(92, 96, 107);
		Border = Color.FromArgb(207, 210, 218);
		Accent = Color.FromArgb(29, 98, 200);
		SelectionBack = Color.FromArgb(205, 225, 252);
		SelectionFore = Color.FromArgb(16, 24, 40);
		Ok = Color.FromArgb(17, 115, 55);
		Bad = Color.FromArgb(184, 28, 28);
		ButtonBack = Color.FromArgb(253, 253, 254);
		ButtonBackHovered = Color.FromArgb(228, 232, 240);
		ButtonBackPressed = Color.FromArgb(212, 218, 230);
		SetFlatDefaults();
	}
}
