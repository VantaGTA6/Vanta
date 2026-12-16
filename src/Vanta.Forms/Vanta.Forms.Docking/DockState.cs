using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Docking;

public struct DockState
{
	public ScrollableControl Container;

	public Control Handle;

	public Control TitleBar;

	public Splitter Splitter;

	public Control OrgDockingParent;

	public Control OrgDockHost;

	public DockStyle OrgDockStyle;

	public Rectangle OrgBounds;
}
