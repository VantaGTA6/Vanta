using System;

namespace Vanta.Forms.Controls.FCTB;

[Flags]
public enum ScrollDirection : ushort
{
	None = 0,
	Left = 1,
	Right = 2,
	Up = 4,
	Down = 8
}
