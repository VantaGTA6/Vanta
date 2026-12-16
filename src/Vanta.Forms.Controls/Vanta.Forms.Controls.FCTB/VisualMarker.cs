using System.Drawing;
using System.Windows.Forms;

namespace Vanta.Forms.Controls.FCTB;

public class VisualMarker
{
	public readonly Rectangle rectangle;

	public virtual Cursor Cursor => Cursors.Hand;

	public VisualMarker(Rectangle rectangle)
	{
		this.rectangle = rectangle;
	}

	public virtual void Draw(Graphics gr, Pen pen)
	{
	}
}
