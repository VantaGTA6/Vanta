using Vanta.Core.Numerics;

namespace Vanta.Core.Rendering;

public class CSMShadowmapCascade
{
	public int Index;

	public Viewport DepthRenderVP;

	public float ZNear;

	public float ZFar;

	public CSMShadowmapCascadeRenderData RenderData;
}
