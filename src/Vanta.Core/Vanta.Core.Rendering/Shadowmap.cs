using Vanta.Core.Shaders;
using SharpDX.Direct3D11;

namespace Vanta.Core.Rendering;

public abstract class Shadowmap
{
	public Texture2D DepthTexture;

	public SamplerState DepthTextureSS;

	public ShaderResourceView DepthTextureSRV;

	public DepthStencilView DepthTextureDSV;

	public RasterizerState DepthRenderRS;

	public DepthStencilState DepthRenderDS;

	protected long GraphicsMemoryUsage;

	public long VramUsage => GraphicsMemoryUsage;

	public abstract void Clear(DeviceContext context);

	public abstract void BeginDepthRender(DeviceContext context, int cascadeIndex);

	public abstract void UpdateRenderVars(ShaderVarBuffer vars);

	public void Dispose()
	{
		GraphicsMemoryUsage = 0L;
		if (DepthTextureSS != null)
		{
			DepthTextureSS.Dispose();
			DepthTextureSS = null;
		}
		if (DepthTextureSRV != null)
		{
			DepthTextureSRV.Dispose();
			DepthTextureSRV = null;
		}
		if (DepthTextureDSV != null)
		{
			DepthTextureDSV.Dispose();
			DepthTextureDSV = null;
		}
		if (DepthRenderRS != null)
		{
			DepthRenderRS.Dispose();
			DepthRenderRS = null;
		}
		if (DepthRenderDS != null)
		{
			DepthRenderDS.Dispose();
			DepthRenderDS = null;
		}
		if (DepthTexture != null)
		{
			DepthTexture.Dispose();
			DepthTexture = null;
		}
	}
}
