using System.Windows.Forms;

namespace Vanta.Forms.Themes;

public class ThemeListView : ListView
{
	private Theme Theme;

	public void SetTheme(Theme theme)
	{
		Theme = theme;
		BackColor = theme.WindowBack;
		ForeColor = theme.Fore;
	}

	protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
	{
		base.OnDrawColumnHeader(e);
	}

	protected override void OnDrawItem(DrawListViewItemEventArgs e)
	{
		base.OnDrawItem(e);
	}

	protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
	{
		base.OnDrawSubItem(e);
	}
}
