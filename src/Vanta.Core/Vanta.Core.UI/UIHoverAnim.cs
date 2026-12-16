namespace Vanta.Core.UI;

public abstract class UIHoverAnim : UIAnim
{
	public UIHoverAnim(UIControl control, float speed = 5f)
		: base(control, speed)
	{
	}

	public override void Update()
	{
		UpdateValue(Control.Hovered);
	}
}
