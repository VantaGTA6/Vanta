using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIClickAnimColour(UIControl control) : UIClickAnim(control, 3f)
{
	public ColourF OffColour = new ColourF(0f);

	public ColourF OnColour = new ColourF(0.1f);

	public override void Update()
	{
		base.Update();
		Control.BackColour = (Additive ? Control.BackColour : new ColourF(0)) + ColourF.Lerp(OffColour, OnColour, Value);
	}
}
