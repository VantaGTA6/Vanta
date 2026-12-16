using Vanta.Core.Numerics;

namespace Vanta.Core.UI;

public class UIShowHideAnim(UIControl control) : UIAnim(control)
{
	public float OffAlpha;

	public float OnAlpha = 1f;

	public override void Update()
	{
		UpdateValue(Control.Visible);
		Control.Alpha = FloatUtil.Lerp(OffAlpha, OnAlpha, Value);
	}
}
