using System.Numerics;

namespace Vanta.Core.UI;

public class UIClickAnimOffset : UIClickAnim
{
	public UIControl OffsetControl;

	public Vector3 OffOffset = Vector3.Zero;

	public Vector3 OnOffset = new Vector3(1f, 1f, 0f);

	public UIClickAnimOffset(UIControl control)
		: base(control)
	{
		OffsetControl = control;
	}

	public override void Update()
	{
		base.Update();
		OffsetControl.Offset = (Additive ? OffsetControl.Offset : Vector3.Zero) + Vector3.Lerp(OffOffset, OnOffset, Value);
	}
}
