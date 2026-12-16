using System;

namespace Vanta.Core.Engine;

[Flags]
public enum InputGamepadAxes
{
	None = 0,
	LThumbNegativeX = 1,
	LThumbPositiveX = 2,
	LThumbNegativeY = 4,
	LThumbPositiveY = 8,
	RThumbNegativeX = 0x10,
	RThumbPositiveX = 0x20,
	RThumbNegativeY = 0x40,
	RThumbPositiveY = 0x80,
	LTrigger = 0x100,
	RTrigger = 0x200
}
