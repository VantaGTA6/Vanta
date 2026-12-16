using System.Runtime.CompilerServices;

namespace Vanta.Core.UI;

public abstract class UIAnim
{
	public UIControl Control;

	public float Speed;

	public float Value;

	public bool Additive;

	public abstract void Update();

	public UIAnim(UIControl control, float speed = 20f)
	{
		Control = control;
		Speed = speed;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public void UpdateValue(bool input)
	{
		Value = CalcNewValue(input, Value, Speed, Control.Canvas.ElapsedTime);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public float CalcNewValue(bool input, float val, float speed)
	{
		return CalcNewValue(input, val, speed, Control.Canvas.ElapsedTime);
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public static float CalcNewValue(bool input, float val, float speed, float elapsed)
	{
		if (input)
		{
			val += speed * elapsed;
			if (val > 1f)
			{
				val = 1f;
			}
		}
		else
		{
			val -= speed * elapsed;
			if (val < 0f)
			{
				val = 0f;
			}
		}
		return val;
	}
}
