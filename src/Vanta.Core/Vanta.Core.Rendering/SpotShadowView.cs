using Vanta.Core.Engine;
using Vanta.Core.Numerics;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public class SpotShadowView : ShadowView
{
	public Viewport DepthRenderVP;

	public Light Light;

	public SpotShadowView(Light light)
	{
		int num = SpotShadowmap.TextureSize.GetInt();
		DepthRenderVP = new Viewport
		{
			Height = num,
			Width = num,
			MaxDepth = 1f,
			MinDepth = 0f,
			X = 0f,
			Y = 0f
		};
		Light = light;
	}

	public override Shadowmap CreateShadowmap(Device device)
	{
		return new SpotShadowmap(device, this);
	}

	public override long EstimateVramUsage()
	{
		return SpotShadowmap.EstimateVramUsage();
	}

	public override void UpdateRenderData()
	{
	}
}
