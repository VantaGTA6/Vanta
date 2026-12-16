using System.Collections.Generic;
using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class MeshEditorUndoStateSet
{
	public Dictionary<Mesh, MeshEditorTransformUndoState[]> Transforms;

	public Dictionary<Mesh, MeshGeometrySubset> Deletions;
}
