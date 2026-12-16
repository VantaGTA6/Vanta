using Vanta.Core.Engine;
using Vanta.Core.Shaders;

namespace Vanta.Core.Rendering;

public class RenderableLight
{
	public Light Light;

	public Shader Shader;

	public LightParams Params;

	public RenderableSceneView SceneView;

	public void Init(Light l)
	{
		Light = l;
		Shader = l.Shader;
		Params = Light.Params;
	}

	public void Update(RenderableCache cache)
	{
		Params = Light.Params;
		if (Params.UseBone)
		{
			LightType type = Params.Type;
			if (type - 2 <= LightType.Spot)
			{
				Light.GetAnimatedBasis(worldSpace: false, out var pos, out var dir, out var tan);
				Params.Position = pos;
				Params.Direction = dir;
				Params.TangentX = tan;
			}
		}
		if (!Params.Disabled && Params.CastShadows && Light.SceneView != null)
		{
			SceneView = cache.GetRenderableSceneView(Light.SceneView);
		}
		else
		{
			SceneView = null;
		}
	}
}
