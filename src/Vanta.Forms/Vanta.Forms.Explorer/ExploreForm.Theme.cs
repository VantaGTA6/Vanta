using System;
using System.Windows.Forms;
using Vanta.Forms.Themes;
using Vanta.Forms.Utilities;

namespace Vanta.Forms.Explorer;

/// <summary>Theme choices in the View menu and in the toolbar.</summary>
public partial class ExploreForm
{
	private readonly ImageList largeIcons = new ImageList();

	private void InitTheme()
	{
		ThemeButton.AddChoices(ViewThemeMenu.DropDownItems);
		OptionsMenu.DropDownItems.Add(Lang.Menu());
		MainToolbar.Items.Add(new ThemeButton());
		MainListView.LargeImageList = largeIcons;
		RefreshIcons(null, null);
		Theme.Changed += RefreshIcons;
		FormClosed += (_, _) => Theme.Changed -= RefreshIcons;
	}

	private void RefreshIcons(object sender, EventArgs e)
	{
		Theme theme = Theme.GetTheme();
		FileGlyphs.Fill(FileIcons16.Icons, 16, theme);
		FileGlyphs.Fill(largeIcons, 48, theme);
	}
}
