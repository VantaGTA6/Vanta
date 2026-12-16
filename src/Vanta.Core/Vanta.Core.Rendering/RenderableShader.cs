using Vanta.Core.Shaders;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class RenderableShader : Renderable<Shader>
{
	public Shader Shader;

	public override void Init(Shader s)
	{
		Item = s;
		Shader = s.Create();
		Shader.Init(Renderer);
		DataSize = Shader.DataSize;
	}

	public override void Load(Device d)
	{
		Shader.Load(d);
	}

	public override void Unload()
	{
		Shader.Unload();
	}
}
