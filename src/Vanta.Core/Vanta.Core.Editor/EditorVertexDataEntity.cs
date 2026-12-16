using Vanta.Core.Engine;

namespace Vanta.Core.Editor;

public class EditorVertexDataEntity : Entity
{
	public Entity SourceEntity;

	public EditorVertexDataEntity(Entity source)
	{
		if (source != null)
		{
			SourceEntity = source;
			CopyFrom(source);
			RenderInMainView = source.RenderInMainView;
			RenderInShadowView = source.RenderInShadowView;
			RenderInEnvmapView = source.RenderInEnvmapView;
			Enabled = source.Enabled;
			Piece = null;
			Lights = null;
			if (BatchLod != null)
			{
				BatchLod = null;
			}
			_ = Batch;
		}
	}
}
