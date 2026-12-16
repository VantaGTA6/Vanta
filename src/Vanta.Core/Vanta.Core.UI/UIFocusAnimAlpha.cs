using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIFocusAnimAlpha(UIControl control) : UIFocusAnim(control)
{
	public float OffAlpha;

	public float OnAlpha = 1f;

	public override void Update()
	{
		base.Update();
		Control.Alpha = FloatUtil.Lerp(OffAlpha, OnAlpha, Value);
	}
}
