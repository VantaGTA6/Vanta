using System;

namespace Vanta.Core.Engine;

[Flags]
public enum VoxelWorldEditFlags : ushort
{
	Values = 1,
	Colour = 2,
	Material = 4,
	All = Values | Colour | Material
}
