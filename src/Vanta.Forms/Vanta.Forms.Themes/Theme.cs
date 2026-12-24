using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Microsoft.Win32;
using Vanta.Core.Engine;
using Vanta.Forms.Controls;
using Vanta.Forms.Controls.FCTB;

namespace Vanta.Forms.Themes;

/// <summary>Meaning of a text colour that has to survive a theme change.</summary>
public enum ThemeRole
{
	Normal,
	Muted,
	Ok,
	Bad,
	Heading,
}

/// <summary>
/// Colours of the application and the code that applies them. The setting UI.Theme holds one of "light", "dark" or
/// "windows" (follow the Windows app mode). Changing it re-themes every open window at once.
/// </summary>
public class Theme
{
	public const string Light = "light";

	public const string Dark = "dark";

	public const string FollowWindows = "windows";

	public bool IsDark;

	/// <summary>True for the high contrast theme: controls keep the drawing Windows gives them.</summary>
	public bool IsNative;

	public Color Muted;

	public Color Border;

	public Color Accent;

	public Color SelectionBack;

	public Color SelectionFore;

	public Color Ok;

	public Color Bad;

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

	public static readonly Setting ThemeSetting = Settings.Register("UI.Theme", SettingType.String, Dark,
		"Application theme: light, dark or windows (follow Windows).", requireRestart: false, debugOnly: false, options: new[] { Light, Dark, FollowWindows });

	private static readonly Dictionary<string, Theme> AllThemes = new Dictionary<string, Theme>
	{
		[Light] = new LightTheme(),
		[Dark] = new DarkTheme(),
	};

	private static readonly ConditionalWeakTable<Control, StrongBox<ThemeRole>> Roles = new();

	private static readonly ConditionalWeakTable<Form, Theme> Themed = new();

	private static Theme highContrast;

	private static Theme announced;

	private static string announcedKey;

	private static bool? windowsLight;

	private static bool hooked;

	/// <summary>Raised on the UI thread after every open window took the new theme.</summary>
	public static event EventHandler Changed;

	/// <summary>Fills the toolbar, menu, status and button colours from the base palette.</summary>
	protected void SetFlatDefaults()
	{
		DisabledBack = Back;
		DisabledFore = Muted;
		ButtonBackChecked = SelectionBack;
		ButtonBorder = Border;
		ButtonStyle = FlatStyle.Flat;
		ButtonUseWindowsStyle = false;
		StatusText = Muted;
		StatusBack = Back;
		StatusGrip = Border;
		StatusGripAccent = Border;
		ToolbarBack = Back;
		ToolbarGrip = Border;
		ToolbarAccent = Back;
		ToolbarShadow = Border;
		ToolbarBorder = Back;
		MenuText = MenuTextHovered = MenuTextPressed = Fore;
		MenuTextChecked = MenuTextCheckedHovered = Fore;
		MenuTextDisabled = Muted;
		MenuBack = Back;
		MenuHovered = ButtonBackHovered;
		MenuBorder = Border;
		PopupBack = TextBack;
		PopupHovered = ButtonBackHovered;
		PopupBorder = Border;
		PopupCheckBack = SelectionBack;
		PopupCheckHover = SelectionBack;
		PopupCheckBorder = Accent;
		ToolStripRenderer = new ThemeToolStripRenderer(this);
	}

	/// <summary>The palette ("light" or "dark") a setting value stands for. Unknown values follow Windows.</summary>
	public static string Resolve(string setting, bool windowsUsesLight)
	{
		string key = Normalize(setting);
		if (key == FollowWindows) return windowsUsesLight ? Light : Dark;
		return key;
	}

	/// <summary>One of the three setting values; anything else becomes "windows".</summary>
	public static string Normalize(string setting)
	{
		string key = (setting ?? "").Trim().ToLowerInvariant();
		return key == Light || key == Dark ? key : FollowWindows;
	}

	public static Theme Get(string palette) => AllThemes[palette];

	public static Theme GetTheme()
	{
		if (SystemInformation.HighContrast) return highContrast ??= new WindowsTheme();
		return AllThemes[Resolve(ThemeSetting.GetString(), windowsLight ??= WindowsUsesLight())];
	}

	private static bool WindowsUsesLight()
	{
		try
		{
			return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is not int value || value != 0;
		}
		catch (Exception e) when (e is System.Security.SecurityException or System.IO.IOException)
		{
			return true;
		}
	}

	/// <summary>Choose a theme, apply it to every open window and remember it.</summary>
	public static void Select(string setting)
	{
		ThemeSetting.Set(Normalize(setting));
		Refresh();
		Settings.Save();
	}

	/// <summary>Light, dark, follow Windows, light...</summary>
	public static string Next(string setting) => Normalize(setting) switch
	{
		Light => Dark,
		Dark => FollowWindows,
		_ => Light,
	};

	private static void Hook()
	{
		if (hooked) return;
		hooked = true;
		ThemeSetting.SettingChanged += (_, _) => RefreshOnUi();
		SystemEvents.UserPreferenceChanged += (_, e) =>
		{
			if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.Accessibility)
			{
				windowsLight = null;
				RefreshOnUi();
			}
		};
		// Windows that never ask for a theme (small dialogs, floating panels) get it as soon as they are on screen.
		Application.Idle += (_, _) => ApplyToWindows();
	}

	private static void RefreshOnUi()
	{
		foreach (Form form in OpenForms())
		{
			if (!form.IsHandleCreated || form.IsDisposed) continue;
			try { form.BeginInvoke(Refresh); }
			catch (InvalidOperationException) { continue; }
			return;
		}
	}

	private static void Refresh()
	{
		ApplyToWindows();
		Theme theme = GetTheme();
		string key = Normalize(ThemeSetting.GetString());
		if (ReferenceEquals(announced, theme) && announcedKey == key) return;
		announced = theme;
		announcedKey = key;
		Changed?.Invoke(null, EventArgs.Empty);
	}

	private static Form[] OpenForms()
	{
		try { return Application.OpenForms.Cast<Form>().ToArray(); }
		catch (InvalidOperationException) { return Array.Empty<Form>(); }
	}

	private static void ApplyToWindows()
	{
		Theme theme = GetTheme();
		foreach (Form form in OpenForms())
		{
			if (form.IsDisposed || form.InvokeRequired || form is Docking.DockOverlay) continue;
			if (Themed.TryGetValue(form, out Theme applied) && ReferenceEquals(applied, theme)) continue;
			Apply(form);
		}
	}

	/// <summary>Gives a label or box a meaning instead of a fixed colour, so it stays readable in every theme.</summary>
	public static void SetRole(Control control, ThemeRole role)
	{
		Roles.GetOrCreateValue(control).Value = role;
		control.ForeColor = GetTheme().ColorOf(role);
	}

	public Color ColorOf(ThemeRole role) => role switch
	{
		ThemeRole.Muted => Muted,
		ThemeRole.Ok => Ok,
		ThemeRole.Bad => Bad,
		ThemeRole.Heading => Accent,
		_ => Fore,
	};

	public static void Apply(Control control)
	{
		Hook();
		Theme theme = GetTheme();
		NativeTheme.SetAppMode(theme);
		ToolStripManager.Renderer = theme.ToolStripRenderer;
		var list = new List<Control> { control };
		RecurseControls(control, list);
		foreach (Control item in list)
		{
			theme.ApplyTo(item);
			NativeTheme.Attach(item, theme);
		}
		foreach (Control item in list)
		{
			if (item is ThemeControl themeControl) themeControl.SetTheme(theme);
			else if (item is ThemePanel themePanel) themePanel.SetTheme(theme);
		}
		if (control is Form form) Themed.AddOrUpdate(form, theme);
		Lang.Apply(control);
		control.Invalidate(invalidateChildren: true);
	}

	private void ApplyTo(Control item)
	{
		if (item is ThemePanel && item.GetType() == typeof(ThemePanel)) return;
		item.ForeColor = Roles.TryGetValue(item, out var role) ? ColorOf(role.Value) : Fore;
		switch (item)
		{
		case ListBox:
		case ListView:
			item.BackColor = WindowBack;
			break;
		case TreeView tree:
			tree.BackColor = WindowBack;
			tree.LineColor = Muted;
			break;
		case TextBoxBase text:
			item.BackColor = text.ReadOnly ? Back : text.Multiline ? WindowBack : TextBack;
			break;
		case ComboBox combo:
			combo.BackColor = TextBack;
			break;
		case UpDownBase:
			item.BackColor = TextBack;
			break;
		case Button button:
			button.BackColor = ButtonBack;
			button.FlatAppearance.BorderColor = IsNative ? Color.Empty : ButtonBorder;
			button.FlatAppearance.CheckedBackColor = ButtonBackChecked;
			button.FlatAppearance.MouseDownBackColor = ButtonBackPressed;
			button.FlatAppearance.MouseOverBackColor = ButtonBackHovered;
			button.FlatStyle = ButtonStyle;
			button.UseVisualStyleBackColor = ButtonUseWindowsStyle;
			break;
		case TabPage page:
			page.UseVisualStyleBackColor = IsNative;
			page.BackColor = Back;
			break;
		case LinkLabel link:
			link.BackColor = Back;
			link.LinkColor = link.VisitedLinkColor = link.ActiveLinkColor = Accent;
			break;
		case PropertyGrid grid:
			ApplyTo(grid);
			break;
		case DataGridView table:
			ApplyTo(table);
			break;
		case FastColoredTextBox code:
			ApplyTo(code);
			break;
		case ToolStrip strip:
			strip.BackColor = Back;
			strip.Renderer = ToolStripRenderer;
			ApplyTo(strip.Items);
			break;
		default:
			item.BackColor = Back;
			break;
		}
	}

	private void ApplyTo(ToolStripItemCollection items)
	{
		foreach (ToolStripItem item in items)
		{
			// Colours fixed by the designer (SystemColors.Control) would stay light on a dark strip.
			if (item is not ToolStripControlHost && item.BackColor.IsSystemColor) item.BackColor = Color.Empty;
			if (item is ToolStripSplitButtonFix split) split.CheckedBorderColor = PopupCheckBorder;
			if (item is ToolStripControlHost { Control: TextBox or ComboBox } host)
			{
				host.BackColor = TextBack;
				host.ForeColor = Fore;
			}
		}
	}

	private void ApplyTo(PropertyGrid grid)
	{
		grid.BackColor = Back;
		grid.HelpForeColor = Fore;
		grid.HelpBackColor = Back;
		grid.HelpBorderColor = Border;
		grid.SelectedItemWithFocusBackColor = SelectionBack;
		grid.SelectedItemWithFocusForeColor = SelectionFore;
		grid.CategoryForeColor = Fore;
		grid.CategorySplitterColor = Border;
		grid.ViewForeColor = Fore;
		grid.ViewBackColor = WindowBack;
		grid.ViewBorderColor = Border;
		grid.DisabledItemForeColor = DisabledFore;
		grid.LineColor = Back;
		grid.CommandsBackColor = ButtonBack;
		grid.CommandsForeColor = Fore;
		grid.CommandsBorderColor = Border;
	}

	private void ApplyTo(DataGridView table)
	{
		table.EnableHeadersVisualStyles = IsNative;
		if (!IsNative) table.BorderStyle = BorderStyle.None;
		table.BackgroundColor = WindowBack;
		table.GridColor = Border;
		table.DefaultCellStyle.BackColor = WindowBack;
		table.DefaultCellStyle.ForeColor = Fore;
		table.DefaultCellStyle.SelectionBackColor = SelectionBack;
		table.DefaultCellStyle.SelectionForeColor = SelectionFore;
		foreach (var header in new[] { table.ColumnHeadersDefaultCellStyle, table.RowHeadersDefaultCellStyle })
		{
			header.BackColor = header.SelectionBackColor = Back;
			header.ForeColor = header.SelectionForeColor = Fore;
		}
	}

	private void ApplyTo(FastColoredTextBox code)
	{
		code.BackColor = WindowBack;
		code.IndentBackColor = Back;
		code.LineNumberColor = Muted;
		code.CaretColor = Fore;
		code.ServiceLinesColor = Border;
		code.FoldingIndicatorColor = Accent;
		code.SelectionColor = Color.FromArgb(IsDark ? 110 : 70, Accent);
		var marks = code.ServiceColors;
		marks.CollapseMarkerBackColor = marks.ExpandMarkerBackColor = ButtonBack;
		marks.CollapseMarkerForeColor = marks.ExpandMarkerForeColor = Fore;
		marks.CollapseMarkerBorderColor = marks.ExpandMarkerBorderColor = Border;
		var syntax = code.SyntaxHighlighter;
		if (syntax == null) return;
		Set(syntax.BlueStyle, Color.Blue, Color.FromArgb(121, 184, 255));
		Set(syntax.BlueBoldStyle, Color.Blue, Color.FromArgb(121, 184, 255));
		Set(syntax.BrownStyle, Color.Brown, Color.FromArgb(230, 170, 130));
		Set(syntax.GrayStyle, Color.DimGray, Color.FromArgb(160, 163, 172));
		Set(syntax.GreenStyle, Color.Green, Color.FromArgb(130, 200, 130));
		Set(syntax.MagentaStyle, Color.DarkMagenta, Color.FromArgb(225, 150, 235));
		Set(syntax.MaroonStyle, Color.Maroon, Color.FromArgb(240, 150, 150));
		Set(syntax.RedStyle, Color.Firebrick, Color.FromArgb(255, 200, 120));
		Set(syntax.BlackStyle, Color.Black, Fore);
		code.Invalidate();

		void Set(Style style, Color light, Color dark)
		{
			if (style is TextStyle text) text.ForeBrush = new SolidBrush(IsDark ? dark : light);
		}
	}

	private static void RecurseControls(Control c, List<Control> l)
	{
		foreach (Control control in c.Controls)
		{
			if (control is ThemeIgnorePanel) continue;
			// The property grid and the numeric boxes colour their own parts; only scroll bars and strips need help.
			if (c is PropertyGrid or UpDownBase or DataGridView && control is not (ToolStrip or ScrollBar))
			{
				if (c is PropertyGrid) RecurseControls(control, l);
				continue;
			}
			if (control is ScrollBar || c.Parent is not PropertyGrid) l.Add(control);
			RecurseControls(control, l);
		}
	}
}
