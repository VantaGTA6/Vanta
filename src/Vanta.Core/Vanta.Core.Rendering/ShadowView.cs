using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public abstract class ShadowView
{
	public abstract Shadowmap CreateShadowmap(Device device);

	public abstract long EstimateVramUsage();

	public abstract void UpdateRenderData();
}
