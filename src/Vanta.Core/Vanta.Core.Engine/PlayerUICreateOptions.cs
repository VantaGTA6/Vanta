using System;

namespace Vanta.Core.Engine;

[Flags]
public enum PlayerUICreateOptions : ulong
{
	None = 0uL,
	All = ulong.MaxValue,
	BaseActions = 1uL,
	CreateUI = 2uL,
	Loadouts = 4uL,
	Menu = 8uL,
	Hotbar = 0x10uL,
	Chatbox = 0x20uL,
	ToolInfo = 0x40uL,
	HoverText = 0x80uL,
	Speedometer = 0x100uL,
	Mainbar = 0x200uL,
	MainbarTools = 0x400uL,
	MainbarObjects = 0x800uL,
	MainbarMaterials = 0x1000uL,
	MainbarHierarchy = 0x2000uL
}
