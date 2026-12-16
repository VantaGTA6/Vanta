using System;

namespace Vanta.Core.Engine;

[Flags]
public enum InputMouseAxes
{
	None = 0,
	NegativeX = 1,
	PositiveX = 2,
	NegativeY = 4,
	PositiveY = 8,
	WheelUp = 0x10,
	WheelDown = 0x20
}
