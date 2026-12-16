using System;

namespace Vanta.Core.Editor;

[Flags]
public enum MeshSelectionMode
{
	None = 0,
	Vertex = 1,
	Edge = 2,
	Face = 4
}
