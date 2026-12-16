using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Vanta.Core.Engine;
using Vanta.Forms.Controls;

namespace Vanta.Forms.Themes;

public class Theme
{
	public Color Back;

	public Color Fore;

	public Color TextBack;

	public Color WindowBack;

	public Color DisabledBack;

	public Color DisabledFore;

	public Color ButtonBack;

	public Color ButtonBackHovered;

	public Color ButtonBackPressed;

	public Color ButtonBackChecked;

	public Color ButtonBorder;

	public FlatStyle ButtonStyle;

	public bool ButtonUseWindowsStyle;

	public Color StatusText;

	public Color StatusBack;

	public Color StatusGrip;

	public Color StatusGripAccent;

	public Color ToolbarBack;

	public Color ToolbarGrip;

	public Color ToolbarAccent;

	public Color ToolbarShadow;

	public Color ToolbarBorder;

	public Color MenuText;

	public Color MenuTextDisabled;

	public Color MenuTextHovered;

	public Color MenuTextPressed;

	public Color MenuTextChecked;

	public Color MenuTextCheckedHovered;

	public Color MenuBack;

	public Color MenuHovered;

	public Color MenuBorder;

	public Color PopupBack;

	public Color PopupHovered;

	public Color PopupBorder;

	public Color PopupCheckBack;

	public Color PopupCheckHover;

	public Color PopupCheckBorder;

	public ThemeToolStripRenderer ToolStripRenderer;

	public static Setting ThemeSetting;

	private static Dictionary<string, Theme> AllThemes;

	static Theme()
	{
		ThemeSetting = Settings.Register("UI.Theme", SettingType.String, "dark", requireRestart: true);
		AllThemes = new Dictionary<string, Theme>();
		AllThemes["windows"] = new WindowsTheme();
		AllThemes["dark"] = new DarkTheme();
	}

	public static void Apply(Control control)
	{
		Theme theme = GetTheme();
		control.BackColor = theme.Back;
		List<Control> list = new List<Control>();
		RecurseControls(control, list);
		foreach (Control item in list)
		{
			Type type = item.GetType();
			if (item is ThemeControl || item is ThemePanel || item is ThemeListView)
			{
				continue;
			}
			if (item is CheckedListBox || item is ListBox)
			{
				item.ForeColor = theme.Fore;
				item.BackColor = theme.TextBack;
			}
			else if (item is ListView)
			{
				item.ForeColor = theme.Fore;
				item.BackColor = theme.WindowBack;
			}
			else if (item is TextBox textBox)
			{
				item.ForeColor = (textBox.ReadOnly ? theme.DisabledFore : theme.Fore);
				Control control2 = item;
				Color backColor;
				if (textBox.ReadOnly)
				{
					backColor = theme.DisabledBack;
				}
				else
				{
					backColor = (textBox.Multiline ? theme.WindowBack : theme.TextBack);
				}
				control2.BackColor = backColor;
			}
			else if (item is Button button)
			{
				item.ForeColor = theme.Fore;
				item.BackColor = theme.ButtonBack;
				button.FlatAppearance.BorderColor = theme.ButtonBorder;
				button.FlatAppearance.CheckedBackColor = theme.ButtonBackChecked;
				button.FlatAppearance.MouseDownBackColor = theme.ButtonBackPressed;
				button.FlatAppearance.MouseOverBackColor = theme.ButtonBackHovered;
				button.FlatStyle = theme.ButtonStyle;
				button.UseVisualStyleBackColor = theme.ButtonUseWindowsStyle;
			}
			else if (item is GroupBox)
			{
				item.ForeColor = theme.Fore;
				item.BackColor = theme.ButtonBack;
			}
			else if (item is TreeView)
			{
				item.ForeColor = theme.Fore;
				item.BackColor = theme.WindowBack;
				(item as TreeView).LineColor = theme.Fore;
			}
			else
			{
				if (item is TabControl || item is TabPage)
				{
					continue;
				}
				if (item is PropertyGrid propertyGrid)
				{
					propertyGrid.BackColor = theme.Back;
					propertyGrid.HelpForeColor = theme.Fore;
					propertyGrid.HelpBackColor = theme.ButtonBack;
					propertyGrid.HelpBorderColor = theme.ButtonBorder;
					propertyGrid.SelectedItemWithFocusBackColor = theme.TextBack;
					propertyGrid.SelectedItemWithFocusForeColor = theme.Fore;
					propertyGrid.CategoryForeColor = theme.Fore;
					propertyGrid.CategorySplitterColor = theme.ButtonBorder;
					propertyGrid.ViewForeColor = theme.Fore;
					propertyGrid.ViewBackColor = theme.Back;
					propertyGrid.ViewBorderColor = theme.ButtonBorder;
					propertyGrid.DisabledItemForeColor = theme.DisabledFore;
					propertyGrid.LineColor = theme.ButtonBorder;
					propertyGrid.CommandsBackColor = theme.ButtonBack;
					propertyGrid.CommandsForeColor = theme.Fore;
					propertyGrid.CommandsBorderColor = theme.ButtonBorder;
				}
				else if (item.Parent is PropertyGrid)
				{
					if (item is ToolStrip toolStrip)
					{
						item.ForeColor = theme.Fore;
						item.BackColor = theme.Back;
						toolStrip.Renderer = theme.ToolStripRenderer;
					}
				}
				else if (item is ToolStrip toolStrip2)
				{
					item.ForeColor = theme.Fore;
					item.BackColor = theme.Back;
					toolStrip2.Renderer = theme.ToolStripRenderer;
					foreach (ToolStripSplitButtonFix item2 in toolStrip2.Items.OfType<ToolStripSplitButtonFix>())
					{
						item2.CheckedBorderColor = theme.PopupCheckBorder;
					}
				}
				else if (type.Name == "FastColoredTextBox")
				{
					item.ForeColor = SystemColors.ControlText;
				}
				else
				{
					item.ForeColor = theme.Fore;
					item.BackColor = theme.Back;
				}
			}
		}
		foreach (Control item3 in list)
		{
			if (item3 is ThemeControl themeControl)
			{
				themeControl.SetTheme(theme);
			}
			else if (item3 is ThemePanel themePanel)
			{
				themePanel.SetTheme(theme);
			}
			else if (item3 is ThemeListView themeListView)
			{
				themeListView.SetTheme(theme);
			}
		}
		if (control is ThemeControl themeControl2)
		{
			themeControl2.SetTheme(theme);
		}
	}

	public static Theme GetTheme()
	{
		string key = ThemeSetting.GetString().ToLowerInvariant();
		if (AllThemes.TryGetValue(key, out var value))
		{
			return value;
		}
		return AllThemes["windows"];
	}

	private static void RecurseControls(Control c, List<Control> l)
	{
		bool flag = c is PropertyGrid;
		if (flag)
		{
			l.Add(c);
		}
		foreach (Control control in c.Controls)
		{
			if (!(control is TabControl) && !(control is ThemeIgnorePanel))
			{
				l.Add(control);
				if (!flag)
				{
					RecurseControls(control, l);
				}
			}
		}
	}

	private static void ItemResetOwnerHack(ToolStripDropDownItem item)
	{
		ToolStripItem ownerItem = item.DropDown.OwnerItem;
		item.DropDown.OwnerItem = null;
		item.DropDown.OwnerItem = ownerItem;
		foreach (ToolStripDropDownItem item2 in item.DropDownItems.OfType<ToolStripDropDownItem>())
		{
			ItemResetOwnerHack(item2);
		}
	}
}
