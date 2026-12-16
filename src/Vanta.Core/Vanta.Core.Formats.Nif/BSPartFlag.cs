using System;

namespace Vanta.Core.Formats.Nif;

[Flags]
public enum BSPartFlag : ushort
{
	PF_EDITOR_VISIBLE = 1,
	PF_START_NET_BONESET = 0x100
}
