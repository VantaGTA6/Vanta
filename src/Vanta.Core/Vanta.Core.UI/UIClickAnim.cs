namespace Vanta.Core.UI;

public abstract class UIClickAnim : UIAnim
{
	public UIClickAnim(UIControl control, float speed = 20f)
		: base(control, speed)
	{
	}

	public override void Update()
	{
		UpdateValue(Control.Pressed);
	}
}
