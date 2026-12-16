using System.Windows.Forms;

namespace Vanta.Forms.Controls;

public class ToolStripFix : ToolStrip
{
	private const uint WM_LBUTTONDOWN = 513u;

	private const uint WM_LBUTTONUP = 514u;

	private static bool down;

	protected override void OnPaint(PaintEventArgs pe)
	{
		base.OnPaint(pe);
	}

	protected override void WndProc(ref Message m)
	{
		if ((long)m.Msg == 514 && !down)
		{
			m.Msg = 513;
			base.WndProc(ref m);
			m.Msg = 514;
		}
		if ((long)m.Msg == 513)
		{
			down = true;
		}
		if ((long)m.Msg == 514)
		{
			down = false;
		}
		base.WndProc(ref m);
	}
}
