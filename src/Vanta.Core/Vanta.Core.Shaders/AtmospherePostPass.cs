using Vanta.Core.Engine;
using Vanta.Core.Rendering;
using SharpDX.Direct3D11;

namespace Vanta.Core.Shaders;

public abstract class AtmospherePostPass
{
	public abstract void Render(DeviceContext context, Renderer renderer, RenderableSceneView view, RenderableSceneViewProjection proj, Atmosphere atmo, Entity ent);
}
