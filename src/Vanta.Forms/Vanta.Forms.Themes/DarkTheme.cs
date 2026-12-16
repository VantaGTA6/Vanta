using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

public class DarkTheme : Theme
{
	public DarkTheme()
	{
		Back = Color.FromArgb(100, 100, 100);
		Fore = Color.White;
		TextBack = Color.FromArgb(140, 140, 140);
		WindowBack = Color.FromArgb(45, 45, 45);
		DisabledBack = Color.FromArgb(125, 125, 125);
		DisabledFore = Color.FromArgb(180, 180, 180);
		ButtonBack = Color.FromArgb(130, 130, 130);
		ButtonBackHovered = Color.FromArgb(160, 160, 160);
		ButtonBackPressed = Color.FromArgb(180, 180, 180);
		ButtonBackChecked = Color.FromArgb(190, 190, 190);
		ButtonBorder = Color.FromArgb(70, 70, 70);
		ButtonStyle = FlatStyle.Flat;
		ButtonUseWindowsStyle = false;
		StatusText = Fore;
		StatusBack = Back;
		StatusGrip = Fore;
		StatusGripAccent = Color.FromArgb(40, 40, 40);
		ToolbarBack = Back;
		ToolbarGrip = Fore;
		ToolbarAccent = Color.FromArgb(160, 160, 160);
		ToolbarShadow = Color.FromArgb(40, 40, 40);
		ToolbarBorder = Color.FromArgb(70, 70, 70);
		MenuText = Fore;
		MenuTextDisabled = TextBack;
		MenuTextHovered = Fore;
		MenuTextPressed = Fore;
		MenuTextChecked = Fore;
		MenuTextCheckedHovered = Fore;
		MenuBack = Back;
		MenuHovered = Color.FromArgb(160, 160, 160);
		MenuBorder = ToolbarBorder;
		PopupBack = WindowBack;
		PopupHovered = Back;
		PopupBorder = ToolbarBorder;
		PopupCheckBack = Color.FromArgb(130, 130, 130);
		PopupCheckHover = Back;
		PopupCheckBorder = Color.FromArgb(160, 160, 240);
		ToolStripRenderer = new ThemeToolStripRenderer(this);
	}
}
