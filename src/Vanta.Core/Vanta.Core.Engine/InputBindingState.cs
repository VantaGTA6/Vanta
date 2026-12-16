namespace Vanta.Core.Engine;

public struct InputBindingState
{
	public float KeyValue;

	public float MouseButtonValue;

	public float GamepadButtonValue;

	public float MouseAxesValue;

	public float GamepadAxesValue;

	public float AnalogValue;

	public float ButtonHoldTime;

	public float ButtonHoldProgress;

	public bool ButtonHoldTrigger;

	public bool ButtonPressed;

	public bool ButtonJustPressed;

	public bool ButtonJustReleased;

	public bool IsActive
	{
		get
		{
			if (AnalogValue == 0f && !ButtonPressed)
			{
				return ButtonJustReleased;
			}
			return true;
		}
	}
}
