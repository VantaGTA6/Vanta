using System.Drawing;

namespace Vanta.Forms.Controls.FCTB;

public class StyleVisualMarker : VisualMarker
{
	public Style Style { get; private set; }

	public StyleVisualMarker(Rectangle rectangle, Style style)
		: base(rectangle)
	{
		Style = style;
	}
}
