using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

public class ThemeColorTable : ProfessionalColorTable
{
	private Theme _theme;

	public Color ButtonCheckedHoveredBorder => _theme.PopupCheckBorder;

	public Color ButtonCheckedHoveredBackground => _theme.PopupCheckHover;

	public Color ButtonCheckedBorder => _theme.PopupCheckBorder;

	public override Color ButtonCheckedGradientBegin => _theme.PopupCheckBack;

	public override Color ButtonCheckedGradientMiddle => _theme.PopupCheckBack;

	public override Color ButtonCheckedGradientEnd => _theme.PopupCheckBack;

	public override Color CheckBackground => _theme.PopupCheckBack;

	public override Color CheckPressedBackground => _theme.PopupCheckHover;

	public override Color CheckSelectedBackground => _theme.PopupCheckHover;

	public override Color ButtonPressedBorder => _theme.MenuBorder;

	public override Color ButtonPressedGradientBegin => _theme.PopupBack;

	public override Color ButtonPressedGradientMiddle => _theme.PopupBack;

	public override Color ButtonPressedGradientEnd => _theme.PopupBack;

	public override Color ButtonSelectedBorder => _theme.PopupCheckBorder;

	public override Color ButtonSelectedGradientBegin => _theme.MenuHovered;

	public override Color ButtonSelectedGradientMiddle => _theme.MenuHovered;

	public override Color ButtonSelectedGradientEnd => _theme.MenuHovered;

	public override Color MenuItemPressedGradientBegin => _theme.PopupBack;

	public override Color MenuItemPressedGradientMiddle => _theme.PopupBack;

	public override Color MenuItemPressedGradientEnd => _theme.PopupBack;

	public override Color MenuItemSelected => _theme.PopupHovered;

	public override Color MenuItemSelectedGradientBegin => _theme.MenuHovered;

	public override Color MenuItemSelectedGradientEnd => _theme.MenuHovered;

	public override Color GripDark => _theme.ToolbarGrip;

	public override Color GripLight => _theme.ToolbarGrip;

	public override Color ImageMarginGradientBegin => _theme.PopupBack;

	public override Color ImageMarginGradientMiddle => _theme.PopupBack;

	public override Color ImageMarginGradientEnd => _theme.PopupBack;

	public override Color MenuStripGradientBegin => _theme.MenuBack;

	public override Color MenuStripGradientEnd => _theme.MenuBack;

	public override Color MenuItemBorder => _theme.MenuBorder;

	public override Color MenuBorder => _theme.MenuBorder;

	public override Color SeparatorDark => _theme.ToolbarShadow;

	public override Color SeparatorLight => _theme.ToolbarAccent;

	public override Color StatusStripGradientBegin => _theme.StatusBack;

	public override Color StatusStripGradientEnd => _theme.StatusBack;

	public override Color ToolStripBorder => _theme.ToolbarBorder;

	public override Color ToolStripDropDownBackground => _theme.PopupBack;

	public override Color ToolStripGradientBegin => _theme.ToolbarBack;

	public override Color ToolStripGradientMiddle => _theme.ToolbarBack;

	public override Color ToolStripGradientEnd => _theme.ToolbarBack;

	public override Color OverflowButtonGradientBegin => _theme.ToolbarBack;

	public override Color OverflowButtonGradientMiddle => _theme.ToolbarBack;

	public override Color OverflowButtonGradientEnd => _theme.ToolbarBack;

	public ThemeColorTable(Theme theme)
	{
		_theme = theme;
		UseSystemColors = theme is WindowsTheme;
	}
}
