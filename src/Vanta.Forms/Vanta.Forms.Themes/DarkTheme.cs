using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

public class DarkTheme : Theme
{
	public DarkTheme()
	{
		IsDark = true;
		Back = Color.FromArgb(32, 33, 37);
		WindowBack = Color.FromArgb(24, 25, 28);
		TextBack = Color.FromArgb(42, 43, 49);
		Fore = Color.FromArgb(232, 233, 237);
		Muted = Color.FromArgb(163, 166, 176);
		Border = Color.FromArgb(58, 60, 68);
		Accent = Color.FromArgb(96, 165, 250);
		SelectionBack = Color.FromArgb(38, 79, 130);
		SelectionFore = Color.White;
		Ok = Color.FromArgb(94, 201, 128);
		Bad = Color.FromArgb(255, 128, 122);
		ButtonBack = Color.FromArgb(48, 50, 57);
		ButtonBackHovered = Color.FromArgb(62, 65, 74);
		ButtonBackPressed = Color.FromArgb(74, 77, 88);
		SetFlatDefaults();
	}
}
