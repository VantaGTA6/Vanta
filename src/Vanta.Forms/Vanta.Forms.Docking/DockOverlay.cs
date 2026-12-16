using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Docking;

public class DockOverlay : Form
{
	public new DockStyle Dock;

	public Control DockHostControl;

	public DockOverlay()
	{
		SuspendLayout();
		BackColor = SystemColors.ActiveCaption;
		ControlBox = false;
		FormBorderStyle = FormBorderStyle.None;
		MaximizeBox = false;
		MinimizeBox = false;
		Name = "DockOverlay";
		Opacity = 0.3;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.Manual;
		Text = "Docking Overlay";
		ResumeLayout(performLayout: false);
	}
}
