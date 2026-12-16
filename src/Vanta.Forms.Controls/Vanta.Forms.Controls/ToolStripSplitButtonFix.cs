using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Controls;

public class ToolStripSplitButtonFix : ToolStripSplitButton
{
	private bool ischecked;

	[Category("Behavior")]
	[Description("Indicates whether or not the ToolStripSplitButtonFix is checked.")]
	[DefaultValue(false)]
	public bool Checked
	{
		get
		{
			return ischecked;
		}
		set
		{
			ischecked = value;
			Invalidate();
		}
	}

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
	public Color CheckedBorderColor { get; set; } = SystemColors.MenuHighlight;

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if (ischecked)
		{
			ControlPaint.DrawBorder(e.Graphics, e.ClipRectangle, CheckedBorderColor, ButtonBorderStyle.Solid);
		}
	}
}
