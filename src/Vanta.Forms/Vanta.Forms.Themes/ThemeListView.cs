using System.Windows.Forms;

namespace Vanta.Forms.Themes;

public class ThemeListView : ListView
{
	public ThemeListView()
	{
		DoubleBuffered = true;
	}

	/// <summary>Windows paints a disabled list light grey whatever its colours: the list is not told, so it keeps the theme's.</summary>
	protected override void WndProc(ref Message m)
	{
		const int WM_ENABLE = 0x000A;
		if (m.Msg != WM_ENABLE) base.WndProc(ref m);
	}
}
