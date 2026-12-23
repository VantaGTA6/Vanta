using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

/// <summary>System colours, used when Windows is in high contrast mode.</summary>
public class WindowsTheme : Theme
{
	public WindowsTheme()
	{
		IsNative = true;
		Muted = SystemColors.GrayText;
		Border = SystemColors.ControlDark;
		Accent = SystemColors.Highlight;
		SelectionBack = SystemColors.Highlight;
		SelectionFore = SystemColors.HighlightText;
		Ok = SystemColors.ControlText;
		Bad = SystemColors.ControlText;
		Back = SystemColors.Control;
		Fore = SystemColors.ControlText;
		TextBack = SystemColors.Window;
		WindowBack = SystemColors.Window;
		DisabledBack = SystemColors.Control;
		DisabledFore = SystemColors.ControlText;
		ButtonBack = SystemColors.Control;
		ButtonBackHovered = Color.White;
		ButtonBackPressed = Color.White;
		ButtonBackChecked = Color.White;
		ButtonBorder = Color.White;
		ButtonStyle = FlatStyle.Standard;
		ButtonUseWindowsStyle = true;
		StatusText = SystemColors.ControlText;
		StatusBack = SystemColors.Control;
		StatusGrip = SystemColors.ControlLightLight;
		StatusGripAccent = SystemColors.ControlDark;
		ToolbarBack = SystemColors.Control;
		ToolbarGrip = SystemColors.ControlLightLight;
		ToolbarAccent = SystemColors.ControlLight;
		ToolbarShadow = SystemColors.ControlDark;
		ToolbarBorder = SystemColors.ControlDark;
		MenuText = SystemColors.ControlText;
		MenuTextDisabled = SystemColors.GrayText;
		MenuTextHovered = SystemColors.ControlText;
		MenuTextPressed = SystemColors.ControlText;
		MenuTextChecked = SystemColors.ControlText;
		MenuTextCheckedHovered = SystemColors.ControlText;
		MenuBack = SystemColors.Menu;
		MenuHovered = SystemColors.ControlLightLight;
		MenuBorder = SystemColors.ControlDark;
		PopupBack = SystemColors.ControlLightLight;
		PopupHovered = SystemColors.MenuBar;
		PopupBorder = SystemColors.MenuBar;
		PopupCheckBack = SystemColors.MenuHighlight;
		PopupCheckHover = SystemColors.MenuHighlight;
		PopupCheckBorder = SystemColors.MenuBar;
		ToolStripRenderer = new ThemeToolStripRenderer(this);
	}
}
