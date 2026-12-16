using System;

namespace Vanta.Core.UI;

[Flags]
public enum UIAnchor
{
	None = 0,
	Left = 1,
	Right = 2,
	Top = 4,
	Bottom = 8,
	All = Left | Right | Top | Bottom,
	LeftFrac = 0x10,
	RightFrac = 0x20,
	TopFrac = 0x40,
	BottomFrac = 0x80,
	Manual = 0x400
}
