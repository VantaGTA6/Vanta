using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class RenderBatch
{
	public int Order;

	public Shader Shader;

	public RenderableShader RenderableShader;

	public RenderList<RenderableMeshInst> Meshes = new RenderList<RenderableMeshInst>();

	public RenderBatch(Shader shader)
	{
		Shader = shader;
		Order = shader.Order;
	}

	public void Clear()
	{
		Meshes.Clear();
	}
}
