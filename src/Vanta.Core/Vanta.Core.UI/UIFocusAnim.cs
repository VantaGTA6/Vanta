namespace Vanta.Core.UI;

public abstract class UIFocusAnim : UIAnim
{
	public UIFocusAnim(UIControl control, float speed = 10f)
		: base(control, speed)
	{
	}

	public override void Update()
	{
		UpdateValue(Control.Focused);
	}
}
