using System;

namespace Vanta.Core.UI;

public class UIAutoHideAnim(UIControl control) : UIAnim(control)
{
	public bool KeepVisibleFlag;

	public float MinVisibleAlpha = 0.75f;

	public float ShowSpeed = 10f;

	public float HideSpeed = 1f;

	public float HideDelay = 1f;

	public float HideTimer;

	public override void Update()
	{
		float elapsedTime = Control.Canvas.ElapsedTime;
		if (KeepVisibleFlag)
		{
			KeepVisibleFlag = false;
			HideTimer = 0f;
			Value += ShowSpeed * elapsedTime;
			if (Value > 1f)
			{
				Value = 1f;
			}
			Value = MathF.Max(Value, MinVisibleAlpha);
		}
		else if (HideTimer <= HideDelay)
		{
			HideTimer += elapsedTime;
		}
		else
		{
			Value -= HideSpeed * elapsedTime;
			if (Value < 0f)
			{
				Value = 0f;
			}
		}
		Control.Visible = Value > 0f;
		Control.Alpha = Value;
	}
}
