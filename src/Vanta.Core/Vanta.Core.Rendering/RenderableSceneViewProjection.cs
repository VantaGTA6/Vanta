using Vanta.Core.Engine;

namespace Vanta.Core.Rendering;

public class RenderableSceneViewProjection
{
	public SceneViewProjection SceneProj;

	public SceneViewProjectionParams Params;

	public Level Level;

	public bool InBackground;

	public bool IsSubProjection;

	public RenderList<RenderableInst> Renderables = new RenderList<RenderableInst>();

	public RenderList<RenderableInst> Lights = new RenderList<RenderableInst>();

	public void Clear()
	{
		Renderables.Clear();
		Lights.Clear();
	}
}
