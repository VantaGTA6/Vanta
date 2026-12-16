using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Vanta.Forms.Controls.FCTB;

[ToolboxItem(false)]
public class UnfocusablePanel : UserControl
{
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Color BackColor2 { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public Color BorderColor { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public new string Text { get; set; }

	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public StringAlignment TextAlignment { get; set; }

	public UnfocusablePanel()
	{
		SetStyle(ControlStyles.Selectable, value: false);
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		using (LinearGradientBrush brush = new LinearGradientBrush(ClientRectangle, BackColor2, BackColor, 90f))
		{
			e.Graphics.FillRectangle(brush, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
		}
		using (Pen pen = new Pen(BorderColor))
		{
			e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
		}
		if (!string.IsNullOrEmpty(Text))
		{
			StringFormat stringFormat = new StringFormat();
			stringFormat.Alignment = TextAlignment;
			stringFormat.LineAlignment = StringAlignment.Center;
			using SolidBrush brush2 = new SolidBrush(ForeColor);
			e.Graphics.DrawString(Text, Font, brush2, new RectangleF(1f, 1f, ClientSize.Width - 2, ClientSize.Height - 2), stringFormat);
		}
	}
}
