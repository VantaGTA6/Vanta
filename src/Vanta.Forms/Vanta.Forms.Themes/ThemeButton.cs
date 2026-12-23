using System;
using System.Windows.Forms;

namespace Vanta.Forms.Themes;

/// <summary>Toolbar button for the theme: a click switches between light and dark, the arrow lists the three choices.</summary>
public class ThemeButton : ToolStripSplitButton
{
	public ThemeButton()
	{
		Name = "ThemeButton";
		Text = "Theme";
		Alignment = ToolStripItemAlignment.Right;
		DisplayStyle = ToolStripItemDisplayStyle.Image;
		AddChoices(DropDownItems);
		ButtonClick += (_, _) => Theme.Select(Theme.GetTheme().IsDark ? Theme.Light : Theme.Dark);
		Theme.Changed += ThemeChanged;
		ThemeChanged(null, null);
	}

	/// <summary>Adds Light, Dark and Follow Windows; the current one is ticked each time the list opens.</summary>
	public static void AddChoices(ToolStripItemCollection items)
	{
		foreach (var (text, value) in new[] { ("Light", Theme.Light), ("Dark", Theme.Dark), ("Follow Windows", Theme.FollowWindows) })
		{
			var item = new ToolStripMenuItem(text) { Name = "Theme_" + value };
			item.Click += (_, _) => Theme.Select(value);
			items.Add(item);
		}
		void Tick(object sender, EventArgs e)
		{
			foreach (ToolStripItem item in items)
				if (item is ToolStripMenuItem menu && menu.Name.StartsWith("Theme_", StringComparison.Ordinal))
					menu.Checked = menu.Name == "Theme_" + Theme.Normalize(Theme.ThemeSetting.GetString());
		}
		if (items.Count > 0 && items[0].Owner is ToolStripDropDown drop) drop.Opening += (s, e) => Tick(s, e);
	}

	private void ThemeChanged(object sender, EventArgs e)
	{
		Theme theme = Theme.GetTheme();
		string setting = Theme.Normalize(Theme.ThemeSetting.GetString());
		var old = Image;
		Image = Glyph.Render(setting == Theme.FollowWindows ? Glyph.Screen : theme.IsDark ? Glyph.Moon : Glyph.Sun, theme.Fore, 16);
		old?.Dispose();
		ToolTipText = "Theme: " + (setting == Theme.FollowWindows ? "Follow Windows" : theme.IsDark ? "Dark" : "Light") + ". Click to switch to " + (theme.IsDark ? "light" : "dark") + ".";
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing) Theme.Changed -= ThemeChanged;
		base.Dispose(disposing);
	}
}
